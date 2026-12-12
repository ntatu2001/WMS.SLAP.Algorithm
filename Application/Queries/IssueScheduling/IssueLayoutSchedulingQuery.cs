using WMS.SLAP.Algorithm.Application.DTOs.IssueResults;

namespace WMS.SLAP.Algorithm.Application.Queries.IssueScheduling
{
    public class IssueLayoutSchedulingQuery : IRequest<IEnumerable<LocationIDTO>>
    {
        public string WarehouseId { get; set; }

        public IssueLayoutSchedulingQuery(string warehouseId)
        {
            WarehouseId = warehouseId;
        }
    }
}
