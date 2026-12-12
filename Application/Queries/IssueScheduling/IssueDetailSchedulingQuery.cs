using WMS.SLAP.Algorithm.Application.DTOs.SchedulingResults;
using WMS.SLAP.Algorithm.Application.DTOs.IssueResults;

namespace WMS.SLAP.Algorithm.Application.Queries.IssueScheduling
{
    public class IssueDetailSchedulingQuery : IRequest<SchedulingResultDTO<IssueSubLotDetailIDTO>>
    {
        public string WarehouseId { get; set; }

        public IssueDetailSchedulingQuery(string warehouseId)
        {
            WarehouseId = warehouseId;
        }
    }
}
