using WMS.SLAP.Algorithm.Application.DTOs.SchedulingResults;
using WMS.SLAP.Algorithm.Application.DTOs.IssueResults;

namespace WMS.SLAP.Algorithm.Application.Queries.IssueScheduling
{
    public class IssueLayoutSchedulingQuery : IRequest<SchedulingResultDTO<LocationIDTO>>
    {
        public string WarehouseId { get; set; }

        public IssueLayoutSchedulingQuery(string warehouseId)
        {
            WarehouseId = warehouseId;
        }
    }
}
