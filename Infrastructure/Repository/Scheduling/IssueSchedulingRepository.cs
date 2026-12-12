using WMS.SLAP.Algorithm.Algorithm.Allocation;
using WMS.SLAP.Algorithm.Algorithm.Core;
using WMS.SLAP.Algorithm.Application.Exceptions;

namespace WMS.SLAP.Algorithm.Infrastructure.Repository.Scheduling
{
    public class IssueSchedulingRepository : BaseRepository, IIssueSchedulingRepository
    {
        public IssueSchedulingRepository(SLAPDbContext context) : base(context)
        {
        }

        /// <summary>
        /// Loads the warehouse and its pending issue lots, then allocates picking locations.
        /// Lots that cannot be served are returned in the result's Unallocated list with a reason.
        /// </summary>
        public async Task<IssueAllocationResult> Execute(string warehouseId)
        {
            // Loaded first so the stock sublots of the issue lots resolve to these tracked locations,
            // which carry the dimensions and warehouse data needed for distances and volumes.
            var warehouse = await GetSchedulingWarehouse(warehouseId);
            var issueLots = await GetIssueLotsByStatus(warehouseId, LotStatus.Pending);

            return new IssueAllocationService().Allocate(warehouseId, issueLots, warehouse.locations);
        }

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

        public async Task<List<IssueLot>> GetIssueLotsByStatus(string warehouseId, LotStatus lotStatus)
        {
            return await _context.IssueLots
                                 .AsSplitQuery()
                                 .Include(x => x.materialLot)
                                    .ThenInclude(x => x.subLots)
                                        .ThenInclude(x => x.location)
                                 .Include(x => x.materialLot)
                                    .ThenInclude(x => x.material)
                                        .ThenInclude(x => x.properties)
                                 .Include(x => x.inventoryIssueEntry)
                                     .ThenInclude(x => x.inventoryIssue)
                                 .Where(x => x.lotStatus == lotStatus && x.inventoryIssueEntry.inventoryIssue.warehouseId == warehouseId)
                                 .ToListAsync();
        }
    }
}
