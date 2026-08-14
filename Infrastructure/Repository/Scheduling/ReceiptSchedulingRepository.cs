using WMS.SLAP.Algorithm.Algorithm.DifferentialEvolutions;
using WMS.SLAP.Algorithm.Algorithm.GeneticAlgorithms;
using WMS.SLAP.Algorithm.Algorithm.TabuSearch;
using WMS.SLAP.Algorithm.Algorithm.Utilities;

namespace WMS.SLAP.Algorithm.Infrastructure.Repository.Scheduling
{
    public class ReceiptSchedulingRepository : BaseRepository, IReceiptSchedulingRepository
    {
        public ReceiptSchedulingRepository(SLAPDbContext context) : base(context)
        {
        }

        #region Main Execution 

        /// <summary>
        /// Retrieve API to implement the scheduling based on the input data.
        /// </summary>
        /// <param name="warehouseId"></param>
        /// <returns></returns>
        /// <exception cref="Exception"></exception>
        public async Task<List<(ReceiptSublot SubLot, double StoragePercentage)>> Execute(string warehouseId, AlgorithmType algorithmType)
        {
            var warehouse = await GetSchedulingWarehouse(warehouseId);
            if (warehouse is null)
            {
                throw new Exception("No result for Warehouse");
            }

            var receiptLots = await GetReceiptLotsByStatus(warehouseId, LotStatus.Pending);
            if (receiptLots == null || receiptLots.Count == 0)
            {
                throw new Exception("No result for Receipt Lots");
            }

            var materials = await GetAllMaterials();
            if (materials is null || materials.Count == 0)
            {
                throw new Exception("No result for Materials");
            }

            UpdateMaterialForReceiptLots(materials, ref receiptLots);

            ValidateReceiptLotMaterialsForSplitting(receiptLots, warehouse);

            // Split receipt lots to multiple receipt sublots based on location volume.
            var receiptSubLots = new List<ReceiptSublot>();
            using (var receiptLotSplitter = new ReceiptLotSplitter(receiptLots, warehouse))
            {
                // Currently, Receipt Sublots do not include the Locations information
                receiptSubLots = receiptLotSplitter.GetReceiptSubLots().ToList();
            }

            // Order by descending based on the movement ratio of a product
            UpdateRequiredLocationNumberForMaterials(receiptSubLots);
            receiptSubLots = receiptSubLots.OrderByDescending(sublot =>
            {
                var material = sublot.GetMaterial();
                return material is not null ? material.GetMovementRatio() : 0.0;
            }).ToList();

            // Retrieve all locations in the warehouse
            var locations = warehouse.locations;
            UpdateMaterialForMaterialLots(materials, ref locations);

            // Retrieve list of available locations and set the values of penalty coefficients.
            var availableLocations = GetAvailableLocations(locations, receiptLots).ToList();
            ValidateAvailableLocations(availableLocations, receiptLots);
            ConstraintsChecking.SetPenaltyCoefficientValues(availableLocations);

            var optimalLocations = new List<Location>();
            if (algorithmType is AlgorithmType.TabuSearch)
            {
                // Find the optimal solution of location assignment for each receipt sublot using Tabu Search algorithm
                TabuSearch tabuSearch = new TabuSearch(receiptSubLots, availableLocations.ToList());
                optimalLocations = tabuSearch.Implement();
            }
            else if (algorithmType is AlgorithmType.GeneticAlgorithm)
            {
                GeneticAlgorithms ga = new GeneticAlgorithms(receiptSubLots, availableLocations.ToList());
                optimalLocations = ga.Implement();
            }
            else if (algorithmType is AlgorithmType.DifferentialEvolution)
            {
                DESolver deSolver = new DESolver();
                optimalLocations = deSolver.Implement(receiptSubLots, availableLocations.ToList());
            }

            // Reallocate for receipt sublots after implementing the SLAP algorithm
            ReceiptSublotReallocation receiptLotReallocation = new ReceiptSublotReallocation();
            var results = receiptLotReallocation.Reallocate(optimalLocations, receiptSubLots);

            return results ?? new List<(ReceiptSublot SubLot, double StoragePercentage)>();

            //var results = AssignLocationsForReceiptSubLots(optimalLocations, receiptSubLots);
            //return results.ToList();
        }

        #endregion

        #region Supporting Methods

        /// <summary>
        /// Assign the Locations to each ReceiptSubLot based on the optimal solution
        /// </summary>
        /// <param name="locations"></param>
        /// <param name="receiptSubLots"></param>
        private IEnumerable<(ReceiptSublot SubLot, double StoragePercentage)> AssignLocationsForReceiptSubLots(List<Location> locations, List<ReceiptSublot> receiptSubLots)
        {
            if (receiptSubLots?.Count > 0 && locations?.Count > 0)
            {
                for (int i = 0; i < receiptSubLots.Count; i++)
                {
                    receiptSubLots[i].UpdateLocation(locations[i]);
                }

                foreach (var receiptSubLot in receiptSubLots)
                {
                    var location = receiptSubLot.location;
                    var storagePercentage = receiptSubLot.GetStoragePercentage(location);

                    yield return (receiptSubLot, storagePercentage);
                }
            }
        }


        private void UpdateRequiredLocationNumberForMaterials(List<ReceiptSublot> receiptSublots)
        {
            var sublotGroups = receiptSublots.GroupBy(x => x.receiptLotId);
            foreach (var group in sublotGroups)
            {
                int sublotCount = group.Count();
                foreach (var sublot in group.ToList())
                {
                    var material = sublot.GetMaterial();
                    if (material is not null)
                    {
                        material.UpdateNumberOfStorageLocations(sublotCount);
                    }
                }    
            }
        }

        /// <summary>
        /// Assign the Material to each receiptLot from materialId in ReceiptEntry
        /// </summary>
        /// <param name="materials"></param>
        /// <param name="receiptLots"></param>
        private void UpdateMaterialForReceiptLots(List<Material> materials, ref List<ReceiptLot> receiptLots)
        {
            var materialDictionary = materials.ToDictionary(x => x.materialId, y => y);

            foreach (var receiptLot in receiptLots)
            {
                var receiptEntry = receiptLot.inventoryReceiptEntry;
                var materialId = receiptEntry is not null ? receiptEntry.materialId : string.Empty;
                if (materialDictionary.TryGetValue(materialId, out Material? material))
                {
                    receiptLot.material = material;
                }
            }
        }

        /// <summary>
        /// Assign the Material to each receiptLot from materialId in ReceiptEntry
        /// </summary>
        /// <param name="materials"></param>
        /// <param name="receiptLots"></param>
        private void UpdateMaterialForMaterialLots(List<Material> materials, ref List<Location> locations)
        {
            var materialDictionary = materials.ToDictionary(x => x.materialId, y => y);

            foreach (var location in locations)
            {
                var materialSublots = location.materialSubLots;
                if (materialSublots?.Count > 0)
                {
                    foreach (var materialSublot in materialSublots)
                    {
                        var materialLot = materialSublot.materialLot;
                        var materialId = materialLot is not null ? materialLot.materialId : string.Empty;
                        if (materialLot is not null && materialDictionary.TryGetValue(materialId, out Material? material))
                        {
                            materialLot.material = material;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Filter the locations which is not full and has the storage level is lower than max acceptable level of receipt material
        /// </summary>
        /// <param name="locations"></param>
        /// <param name="receiptLots"></param>
        /// <returns></returns>
        private IEnumerable<Location> GetAvailableLocations(List<Location> locations, List<ReceiptLot> receiptLots)
        {
            var maxAcceptableLevel = receiptLots.Max(lot =>
            {
                var material = lot.material;
                return material is not null ? material.GetLimitStorageLevel() : 0.0;
            });

            return locations.Where(location => location.GetCurrentStoragePercentage() < 1.0 && location.GetStorageLevel() <= maxAcceptableLevel);
        }

        /// <summary>
        /// Verify that the warehouse's location volume and every material's PacketSize/PacketVolume
        /// are valid before splitting receipt lots into sublots. Without this check, a material missing
        /// these properties silently produces zero sublots (packetQuantityPerLocation = 0) instead of
        /// an error, which later surfaces as a misleading "No result" exception.
        /// </summary>
        /// <param name="receiptLots"></param>
        /// <param name="warehouse"></param>
        /// <exception cref="Exception"></exception>
        private void ValidateReceiptLotMaterialsForSplitting(List<ReceiptLot> receiptLots, Warehouse warehouse)
        {
            var locationVolume = warehouse?.locations?.Count > 0 ? warehouse.GetLocationVolume() : 0;
            if (locationVolume <= 0)
            {
                throw new Exception($"Không thể xác định thể tích vị trí lưu trữ của kho {warehouse?.warehouseId}. Vui lòng kiểm tra property Length/Width/Height của các location trong kho.");
            }

            var invalidMaterials = receiptLots
                .Select(lot => lot.material)
                .Where(material => material is not null)
                .DistinctBy(material => material.materialId)
                .Select(material => new
                {
                    material.materialId,
                    PacketSize = material.GetPacketSize(),
                    PacketVolume = material.GetPacketVolume()
                })
                .Where(x => x.PacketSize <= 0 || x.PacketVolume <= 0)
                .ToList();

            if (invalidMaterials.Count > 0)
            {
                var details = string.Join(", ", invalidMaterials.Select(x => $"{x.materialId} (PacketSize={x.PacketSize}, PacketVolume={x.PacketVolume})"));
                throw new Exception($"Không thể tách lô hàng vì các material sau thiếu hoặc có giá trị PacketSize/PacketVolume không hợp lệ: {details}. Vui lòng kiểm tra property PacketSize và VolumePacket (hoặc Length/Width/Height) của material.");
            }
        }

        /// <summary>
        /// Verify that every material in the pending receipt lots has at least one eligible location,
        /// and that the algorithm has more than one available location to work with (Tabu Search needs
        /// at least two locations to build neighbor-swap candidate solutions).
        /// </summary>
        /// <param name="availableLocations"></param>
        /// <param name="receiptLots"></param>
        /// <exception cref="Exception"></exception>
        private void ValidateAvailableLocations(List<Location> availableLocations, List<ReceiptLot> receiptLots)
        {
            var materialsWithoutLocation = receiptLots
                .Select(lot => lot.material)
                .Where(material => material is not null)
                .DistinctBy(material => material.materialId)
                .Where(material => !availableLocations.Any(location => location.GetStorageLevel() <= material.GetLimitStorageLevel()))
                .Select(material => material.materialId)
                .ToList();

            if (materialsWithoutLocation.Count > 0)
            {
                throw new Exception($"Không có vị trí lưu trữ phù hợp cho material {string.Join(", ", materialsWithoutLocation)}. Vui lòng kiểm tra property StorageLevel của material và cấu hình vị trí trong kho.");
            }

            if (availableLocations.Count < 2)
            {
                throw new Exception("Không đủ vị trí lưu trữ khả dụng để thực hiện thuật toán xếp kho (cần tối thiểu 2 vị trí).");
            }
        }

        #endregion

        #region Retrieve Database

        public async Task<Warehouse> GetSchedulingWarehouse(string warehouseId)
        {
            var warehouse = await _context.Warehouses
                                .Include(s => s.properties)
                                .Include(s => s.locations)
                                    .ThenInclude(s => s.materialSubLots)
                                        .ThenInclude(s => s.materialLot)
                                .Include(s => s.locations)
                                    .ThenInclude(s => s.properties)
                                .FirstOrDefaultAsync(x => x.warehouseId == warehouseId);

            if (warehouse is not null && warehouse.locations?.Count > 0)
            {
                return warehouse;
            }

            throw new Exception($"There is no existing warehouse with warehouseId = {warehouseId}");
        }

        public async Task<List<ReceiptLot>> GetReceiptLotsByStatus(string warehouseId, LotStatus lotStatus)
        {
            return await _context.ReceiptLots
                                .Include(x => x.inventoryReceiptEntry)
                                    .ThenInclude(x => x.inventoryReceipt)
                                .Where(x => x.lotStatus == lotStatus && x.inventoryReceiptEntry.inventoryReceipt.warehouseId == warehouseId)
                                .ToListAsync();
        }

        public async Task<List<Material>> GetAllMaterials()
        {
            var materials = await _context.Materials
                                .Include(x => x.properties)
                                .AsNoTracking()
                                .ToListAsync();

            return materials;
        }

        #endregion
    }
}
