using WMS.SLAP.Algorithm.Application.DTOs.SchedulingResults;
using WMS.SLAP.Algorithm.Application.DTOs.ReceiptResults;

namespace WMS.SLAP.Algorithm.Application.Queries.ReceiptScheduling
{
    public class ReceiptLayoutSchedulingQuery : IRequest<SchedulingResultDTO<LocationRDTO>>
    {
        public string WarehouseId { get; set; }
        public string AlgorithmType { get; set; }

        public ReceiptLayoutSchedulingQuery(string warehouseId, string algorithmType)
        {
            WarehouseId = warehouseId;
            AlgorithmType = algorithmType;
        }
    }
}
