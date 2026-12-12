using System.Diagnostics;
using WMS.SLAP.Algorithm.Algorithm.Core;
using WMS.SLAP.Algorithm.Domain.Exceptions;

namespace WMS.SLAP.Algorithm.Algorithm.Allocation
{
    /// <summary>
    /// Allocates storage locations to pending receipt lots. Works on loaded entities only
    /// (no database access), so the whole flow can be unit tested.
    ///
    /// Steps:
    ///  1. Reject lots that cannot be split (unknown material, invalid packet data or StorageLevel) with a reason.
    ///  2. Split the remaining lots into sublots sized to one standard location.
    ///  3. Solve the assignment with the requested algorithm (hard capacity and level constraints).
    ///  4. Consolidate: move sublots into closer allocated locations that still have room.
    ///  5. Verify no location exceeds its volume and report every sublot that got no location.
    /// </summary>
    public class ReceiptAllocationService
    {
        private const double VolumeTolerance = 1e-9;
        private readonly AlgorithmOptions options;

        public ReceiptAllocationService(AlgorithmOptions options)
        {
            this.options = options;
        }

        public ReceiptAllocationResult Allocate(Warehouse warehouse, IReadOnlyList<ReceiptLot> receiptLots, AlgorithmType algorithm)
        {
            var stopwatch = Stopwatch.StartNew();
            var locations = (IReadOnlyList<Location>?)warehouse.locations ?? Array.Empty<Location>();

            if (receiptLots.Count == 0)
            {
                return new ReceiptAllocationResult
                {
                    Algorithm = algorithm,
                    Locations = locations,
                    Message = "Không có lô nhập kho nào đang chờ phân bổ.",
                    ElapsedMilliseconds = stopwatch.ElapsedMilliseconds
                };
            }

            double standardVolume = GetStandardLocationVolume(warehouse);
            var unallocated = new List<UnallocatedItem>();
            var splitter = new ReceiptLotSplitter(Array.Empty<ReceiptLot>(), standardVolume);

            var validLots = new List<ReceiptLot>();
            foreach (var lot in receiptLots)
            {
                var reason = ValidateLot(lot, splitter, standardVolume);
                if (reason is null)
                    validLots.Add(lot);
                else
                    unallocated.Add(new UnallocatedItem(string.Empty, lot.receiptLotId, GetMaterialId(lot), lot.importedQuantity, reason,
                                                        lot.material?.materialName ?? string.Empty));
            }

            var subLots = new ReceiptLotSplitter(validLots, standardVolume).GetReceiptSubLots().ToList();

            // Movement ratio = Tp / Sp, where Sp is the number of locations the material will occupy:
            // count the sublots of all lots of the same material together.
            foreach (var group in subLots.GroupBy(s => s.GetMaterial()!.materialId))
            {
                int count = group.Count();
                foreach (var material in group.Select(s => s.GetMaterial()!).Distinct())
                    material.UpdateNumberOfStorageLocations(count);
            }

            // Highest movement ratio first: the order greedy construction and decoders follow.
            subLots = subLots.OrderByDescending(s => s.GetMaterial()!.GetMovementRatio()).ToList();

            var problem = AssignmentProblem.Create(subLots, locations, options.MinCandidatesPerSubLot);
            var solver = SlapSolverFactory.Create(algorithm);
            var solution = solver.Solve(problem, options);

            var assignedLocations = new Dictionary<Location, List<int>>(ReferenceEqualityComparer.Instance);
            for (int i = 0; i < subLots.Count; i++)
            {
                int j = solution.LocationOf[i];
                if (j == AssignmentProblem.Unassigned)
                {
                    var subLot = subLots[i];
                    unallocated.Add(new UnallocatedItem(subLot.receiptSublotId, subLot.receiptLotId, subLot.GetMaterialId(),
                                                        subLot.importedQuantity, problem.DescribeUnassigned(i),
                                                        subLot.GetMaterialName() ?? string.Empty));
                    continue;
                }

                var location = problem.Locations[j];
                if (!assignedLocations.TryGetValue(location, out var list))
                    assignedLocations[location] = list = new List<int>();
                list.Add(i);
            }

            Consolidate(problem, assignedLocations);

            var allocated = new List<(ReceiptSublot SubLot, double StoragePercentage)>();
            double objective = 0;
            foreach (var (location, subLotIndices) in assignedLocations.OrderBy(x => x.Key.GetDistanceToIOPoint()))
            {
                foreach (var i in subLotIndices)
                {
                    var subLot = subLots[i];
                    location.AddReceiptSublot(subLot);
                    subLot.UpdateLocation(location);
                    allocated.Add((subLot, subLot.GetStoragePercentage(location)));
                    objective += problem.MovementRatio[i] * location.GetDistanceToIOPoint();
                }
            }

            EnsureNoLocationOverfilled(problem, assignedLocations);

            int totalSubLots = subLots.Count;
            string message = unallocated.Count == 0
                ? $"Đã phân bổ {allocated.Count}/{totalSubLots} sublot."
                : $"Đã phân bổ {allocated.Count}/{totalSubLots} sublot; {unallocated.Count} sublot/lô không phân bổ được (xem danh sách Unallocated).";

            return new ReceiptAllocationResult
            {
                Allocated = allocated,
                Unallocated = unallocated,
                Algorithm = algorithm,
                ObjectiveValue = objective,
                Diagnostics = solution.Diagnostics,
                Message = message,
                Locations = locations,
                ElapsedMilliseconds = stopwatch.ElapsedMilliseconds
            };
        }

        /// <summary>
        /// Volume of a standard location: the most common volume among the locations with a valid id and
        /// dimensions (ties go to the smaller volume). Using the first location of the warehouse failed
        /// when that location had missing dimensions or a different size.
        /// </summary>
        public static double GetStandardLocationVolume(Warehouse warehouse)
        {
            var volumes = (warehouse.locations ?? new List<Location>())
                .Where(l => l.TryGetLocationIdentification(out _, out _, out _, out _, out _))
                .Select(l => Math.Round(l.GetLocationVolume(), 6))
                .Where(v => v > 0)
                .GroupBy(v => v)
                .OrderByDescending(g => g.Count())
                .ThenBy(g => g.Key)
                .Select(g => g.Key)
                .ToList();

            if (volumes.Count == 0)
            {
                throw new SchedulingException("InvalidWarehouseConfiguration",
                    $"Không xác định được thể tích vị trí lưu trữ của kho {warehouse.warehouseId}. " +
                    "Vui lòng kiểm tra mã vị trí và các property Length/Width/Height của các vị trí trong kho.");
            }

            return volumes[0];
        }

        private static string GetMaterialId(ReceiptLot lot) =>
            lot.material?.materialId ?? lot.inventoryReceiptEntry?.materialId ?? string.Empty;

        /// <summary>Returns why a lot cannot be split into sublots, or null when it can.</summary>
        private static string? ValidateLot(ReceiptLot lot, ReceiptLotSplitter splitter, double standardVolume)
        {
            var material = lot.material;
            if (material is null)
                return $"Không tìm thấy material '{GetMaterialId(lot)}' của lô nhập.";
            if (lot.importedQuantity <= 0)
                return $"Số lượng nhập không hợp lệ ({lot.importedQuantity}).";
            if (material.GetPacketSize() <= 0)
                return $"Material '{material.materialId}' thiếu hoặc có property PacketSize không hợp lệ.";
            if (material.GetPacketVolume() <= 0)
                return $"Material '{material.materialId}' thiếu hoặc có thể tích kiện không hợp lệ (property VolumePacket hoặc Length/Width/Height).";
            if (material.GetLimitStorageLevel() <= 0)
                return $"Material '{material.materialId}' thiếu hoặc có property StorageLevel không hợp lệ.";
            if (splitter.GetPacketQuantityPerLocation(material) <= 0)
                return $"Thể tích một kiện của material '{material.materialId}' ({material.GetPacketVolume():0.###} m³) lớn hơn thể tích vị trí lưu trữ ({standardVolume:0.###} m³).";

            return null;
        }

        /// <summary>
        /// Moves sublots from farther allocated locations into closer allocated locations that still have
        /// room and an allowed level, which lowers the travel cost and frees locations. Capacity is
        /// tracked cumulatively, so a location never receives more than its free volume.
        /// </summary>
        private static void Consolidate(AssignmentProblem problem, Dictionary<Location, List<int>> assigned)
        {
            var indexOf = new Dictionary<Location, int>(ReferenceEqualityComparer.Instance);
            for (int j = 0; j < problem.LocationCount; j++)
                indexOf[problem.Locations[j]] = j;

            var ordered = assigned.Keys.OrderBy(l => problem.Distance[indexOf[l]]).ToList();
            var remaining = ordered.ToDictionary(
                l => l,
                l => problem.FreeVolume[indexOf[l]] - assigned[l].Sum(i => problem.SubLotVolume[i]),
                (IEqualityComparer<Location>)ReferenceEqualityComparer.Instance);

            for (int index = 1; index < ordered.Count; index++)
            {
                var from = ordered[index];
                foreach (var i in assigned[from].ToList())
                {
                    for (int target = 0; target < index; target++)
                    {
                        var to = ordered[target];
                        if (problem.Level[indexOf[to]] > problem.LimitLevel[i] ||
                            problem.SubLotVolume[i] > remaining[to] + VolumeTolerance)
                            continue;

                        assigned[from].Remove(i);
                        assigned[to].Add(i);
                        remaining[to] -= problem.SubLotVolume[i];
                        remaining[from] += problem.SubLotVolume[i];
                        break;
                    }
                }
            }

            foreach (var empty in assigned.Where(x => x.Value.Count == 0).Select(x => x.Key).ToList())
                assigned.Remove(empty);
        }

        /// <summary>Last line of defence: an allocation that overfills a location is a bug, never a result.</summary>
        private static void EnsureNoLocationOverfilled(AssignmentProblem problem, Dictionary<Location, List<int>> assigned)
        {
            var indexOf = new Dictionary<Location, int>(ReferenceEqualityComparer.Instance);
            for (int j = 0; j < problem.LocationCount; j++)
                indexOf[problem.Locations[j]] = j;

            foreach (var (location, subLotIndices) in assigned)
            {
                int j = indexOf[location];
                double volume = subLotIndices.Sum(i => problem.SubLotVolume[i]);
                if (volume > problem.FreeVolume[j] + 1e-6)
                    throw new InvalidOperationException($"Location {location.locationId} would exceed its capacity.");
                if (subLotIndices.Any(i => problem.Level[j] > problem.LimitLevel[i]))
                    throw new InvalidOperationException($"Location {location.locationId} is above the allowed storage level.");
            }
        }
    }
}
