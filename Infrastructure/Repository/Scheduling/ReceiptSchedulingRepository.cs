using Microsoft.Extensions.Options;
using WMS.SLAP.Algorithm.Algorithm.Allocation;
using WMS.SLAP.Algorithm.Algorithm.Core;
using WMS.SLAP.Algorithm.Application.Exceptions;

namespace WMS.SLAP.Algorithm.Infrastructure.Repository.Scheduling
{
    public class ReceiptSchedulingRepository : BaseRepository, IReceiptSchedulingRepository
    {
        private readonly AlgorithmOptions _options;

        public ReceiptSchedulingRepository(SLAPDbContext context, IOptions<AlgorithmOptions> options) : base(context)
        {
            _options = options.Value;
        }

        /// <summary>
        /// Loads the warehouse and its pending receipt lots, then allocates storage locations
        /// with the requested algorithm. Lots or sublots that cannot be placed are returned in
        /// the result's Unallocated list with a reason instead of failing the whole request.
        /// </summary>
        public async Task<ReceiptAllocationResult> Execute(string warehouseId, AlgorithmType algorithmType)
        {
            var warehouse = await GetSchedulingWarehouse(warehouseId);
            var receiptLots = await GetReceiptLotsByStatus(warehouseId, LotStatus.Pending);

            // ReceiptLot.material is not mapped by EF: attach it from the receipt entry's materialId.
            var materialIds = receiptLots.Select(l => l.inventoryReceiptEntry?.materialId)
                                         .Where(id => !string.IsNullOrEmpty(id))
                                         .Select(id => id!)
                                         .Distinct()
                                         .ToList();

            var materials = await GetMaterials(materialIds);
            foreach (var receiptLot in receiptLots)
            {
                var materialId = receiptLot.inventoryReceiptEntry?.materialId;
                if (materialId is not null && materials.TryGetValue(materialId, out var material))
                    receiptLot.material = material;
            }

            return new ReceiptAllocationService(_options).Allocate(warehouse, receiptLots, algorithmType);
        }

        #region Retrieve Database

        /// <summary>
        /// Loads the warehouse with its locations, their dimensions and the existing stock (with material
        /// data, needed for the occupied volume). Split queries avoid the cartesian explosion of
        /// locations x sublots x properties in a single SQL result.
        /// </summary>
        public async Task<Warehouse> GetSchedulingWarehouse(string warehouseId)
        {
            var warehouse = await _context.Warehouses
                                .AsSplitQuery()
                                .Include(s => s.properties)
                                .Include(s => s.locations)
                                    .ThenInclude(s => s.properties)
                                .Include(s => s.locations)
                                    .ThenInclude(s => s.materialSubLots)
                                        .ThenInclude(s => s.materialLot)
                                            .ThenInclude(s => s.material)
                                                .ThenInclude(s => s.properties)
                                .FirstOrDefaultAsync(x => x.warehouseId == warehouseId);

            if (warehouse is null || warehouse.locations is null || warehouse.locations.Count == 0)
                throw new EntityNotFoundException(nameof(Warehouse), warehouseId);

            return warehouse;
        }

        public async Task<List<ReceiptLot>> GetReceiptLotsByStatus(string warehouseId, LotStatus lotStatus)
        {
            return await _context.ReceiptLots
                                .Include(x => x.inventoryReceiptEntry)
                                    .ThenInclude(x => x.inventoryReceipt)
                                .Where(x => x.lotStatus == lotStatus && x.inventoryReceiptEntry.inventoryReceipt.warehouseId == warehouseId)
                                .OrderBy(x => x.receiptLotId)
                                .ToListAsync();
        }

        /// <summary>
        /// Loads only the materials referenced by the receipt lots. Tracked queries return the same
        /// instances already attached to the warehouse stock, so each material is one object per request.
        /// </summary>
        public async Task<Dictionary<string, Material>> GetMaterials(IReadOnlyCollection<string> materialIds)
        {
            if (materialIds.Count == 0)
                return new Dictionary<string, Material>();

            var ids = materialIds.ToArray();
            return await _context.Materials
                                 .Include(x => x.properties)
                                 .Where(x => ids.Contains(x.materialId))
                                 .ToDictionaryAsync(x => x.materialId);
        }

        #endregion
    }
}
