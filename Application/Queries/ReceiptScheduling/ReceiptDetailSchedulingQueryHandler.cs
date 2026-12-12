using WMS.SLAP.Algorithm.Application.DTOs.ReceiptResults;

namespace WMS.SLAP.Algorithm.Application.Queries.ReceiptScheduling
{
    public class ReceiptDetailSchedulingQueryHandler : IRequestHandler<ReceiptDetailSchedulingQuery, IEnumerable<ReceiptSubLotDetailRDTO>>
    {
        private readonly IReceiptSchedulingRepository _schedulingRepository;

        public ReceiptDetailSchedulingQueryHandler(IReceiptSchedulingRepository schedulingRepository)
        {
            _schedulingRepository = schedulingRepository;
        }

        public async Task<IEnumerable<ReceiptSubLotDetailRDTO>> Handle(ReceiptDetailSchedulingQuery request, CancellationToken cancellationToken)
        {
            var algorithmType = AlgorithmTypeParser.Parse(request.AlgorithmType);
            var result = await _schedulingRepository.Execute(request.WarehouseId, algorithmType);
            SchedulingResultGuard.EnsureComplete(result);

            var items = result.Allocated.Select(x => new ReceiptSubLotDetailRDTO(receiptSublotId: x.SubLot.receiptSublotId,
                                                                                  materialId: x.SubLot.GetMaterialId(),
                                                                                  materialName: x.SubLot.GetMaterialName(),
                                                                                  importedQuantity: x.SubLot.importedQuantity,
                                                                                  storagePercentage: x.StoragePercentage,
                                                                                  locationId: x.SubLot.locationId,
                                                                                  lotNumber: x.SubLot.receiptLotId))
                                        .ToList();

            return items;
        }
    }
}
