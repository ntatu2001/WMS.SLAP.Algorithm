using System.Diagnostics;
using WMS.SLAP.Algorithm.Algorithm.Core;

namespace WMS.SLAP.Algorithm.Algorithm.Allocation
{
    /// <summary>
    /// Allocates picking locations to pending issue lots. Works on loaded entities only.
    ///
    /// Issue lots are served first-come first-served (issue date, then id). A lot is either picked in
    /// full, from the stock sublots of this warehouse nearest the I/O point, or not at all: when the
    /// remaining stock is short it is reported in Unallocated with the missing quantity, and no stock
    /// is reserved for it, so later lots of the same material lot can still be served.
    /// </summary>
    public class IssueAllocationService
    {
        private const double QuantityTolerance = 1e-9;

        public IssueAllocationResult Allocate(string warehouseId, IReadOnlyList<IssueLot> issueLots, IReadOnlyList<Location>? locations = null)
        {
            var stopwatch = Stopwatch.StartNew();
            var allocated = new List<(IssueSublot SubLot, double StoragePercentage)>();
            var unallocated = new List<UnallocatedItem>();

            if (issueLots.Count == 0)
            {
                return new IssueAllocationResult
                {
                    Locations = locations ?? Array.Empty<Location>(),
                    Message = "Không có lô xuất kho nào đang chờ phân bổ.",
                    ElapsedMilliseconds = stopwatch.ElapsedMilliseconds
                };
            }

            // Quantity still free in each stock sublot, shared by all issue lots of this run.
            var remaining = new Dictionary<string, double>();
            double Remaining(MaterialSubLot subLot) =>
                remaining.TryGetValue(subLot.materialSubLotId, out var quantity) ? quantity : subLot.existingQuantity;

            var ordered = issueLots
                .OrderBy(l => l.inventoryIssueEntry?.inventoryIssue?.issueDate ?? DateTime.MaxValue)
                .ThenBy(l => l.issueLotId, StringComparer.Ordinal)
                .ToList();

            foreach (var issueLot in ordered)
            {
                var materialLot = issueLot.materialLot;
                string materialId = materialLot?.materialId ?? issueLot.inventoryIssueEntry?.materialId ?? string.Empty;
                string materialName = issueLot.material?.materialName ?? materialLot?.material?.materialName ?? string.Empty;

                if (materialLot is null)
                {
                    unallocated.Add(new UnallocatedItem(string.Empty, issueLot.issueLotId, materialId, issueLot.requestedQuantity,
                        $"Lô xuất không gắn với lô hàng tồn kho nào (materialLotId = '{issueLot.materialLotId}').",
                        materialName));
                    continue;
                }

                if (issueLot.requestedQuantity <= 0)
                {
                    unallocated.Add(new UnallocatedItem(string.Empty, issueLot.issueLotId, materialId, issueLot.requestedQuantity,
                        $"Số lượng yêu cầu không hợp lệ ({issueLot.requestedQuantity}).",
                        materialName));
                    continue;
                }

                // Only stock that is physically in this warehouse, nearest the I/O point first.
                var sources = (materialLot.subLots ?? new List<MaterialSubLot>())
                    .Where(s => s.location is not null
                             && string.Equals(s.location.warehouseId, warehouseId, StringComparison.OrdinalIgnoreCase)
                             && Remaining(s) > QuantityTolerance)
                    .OrderBy(s => s.location.GetDistanceToIOPoint())
                    .ThenBy(s => s.materialSubLotId, StringComparer.Ordinal)
                    .ToList();

                double available = sources.Sum(Remaining);
                if (available + QuantityTolerance < issueLot.requestedQuantity)
                {
                    unallocated.Add(new UnallocatedItem(string.Empty, issueLot.issueLotId, materialId, issueLot.requestedQuantity,
                        $"Tồn kho lô {materialLot.lotNumber} trong kho {warehouseId} không đủ: yêu cầu {issueLot.requestedQuantity}, " +
                        $"còn khả dụng {available} (thiếu {issueLot.requestedQuantity - available}).",
                        materialName));
                    continue;
                }

                double toPick = issueLot.requestedQuantity;
                for (int index = 0; index < sources.Count && toPick > QuantityTolerance; index++)
                {
                    var source = sources[index];
                    double quantity = Math.Min(Remaining(source), toPick);
                    toPick -= quantity;
                    remaining[source.materialSubLotId] = Remaining(source) - quantity;

                    var issueSublot = new IssueSublot(issueSublotId: $"{issueLot.issueLotId}_{index}",
                                                      requestedQuantity: quantity,
                                                      materialSublotId: source.materialSubLotId,
                                                      issueLotId: issueLot.issueLotId);
                    issueSublot.UpdateMaterialSublot(source);
                    issueSublot.UpdateIssueLot(issueLot);
                    allocated.Add((issueSublot, issueSublot.GetStoragePercentage()));
                }
            }

            int servedLots = ordered.Count - unallocated.Count;
            string message = unallocated.Count == 0
                ? $"Đã phân bổ vị trí lấy hàng cho {servedLots}/{ordered.Count} lô xuất."
                : $"Đã phân bổ vị trí lấy hàng cho {servedLots}/{ordered.Count} lô xuất; {unallocated.Count} lô không phân bổ được (xem danh sách Unallocated).";

            return new IssueAllocationResult
            {
                Allocated = allocated,
                Unallocated = unallocated,
                Locations = locations ?? Array.Empty<Location>(),
                Message = message,
                ElapsedMilliseconds = stopwatch.ElapsedMilliseconds
            };
        }
    }
}
