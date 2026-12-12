using WMS.SLAP.Algorithm.Application.DTOs.ReceiptResults;

namespace WMS.SLAP.Algorithm.Application.Queries.ReceiptScheduling
{
    public class ReceiptLayoutSchedulingQueryHandler : IRequestHandler<ReceiptLayoutSchedulingQuery, IEnumerable<LocationRDTO>>
    {
        private readonly IReceiptSchedulingRepository _schedulingRepository;

        public ReceiptLayoutSchedulingQueryHandler(IReceiptSchedulingRepository schedulingRepository)
        {
            _schedulingRepository = schedulingRepository;
        }

        public async Task<IEnumerable<LocationRDTO>> Handle(ReceiptLayoutSchedulingQuery request, CancellationToken cancellationToken)
        {
            var algorithmType = AlgorithmTypeParser.Parse(request.AlgorithmType);

            // The scheduling run already loaded the warehouse locations with their stock: reuse them.
            var result = await _schedulingRepository.Execute(request.WarehouseId, algorithmType);
            SchedulingResultGuard.EnsureComplete(result);

            var subLotsByLocation = result.Allocated
                .GroupBy(x => x.SubLot.locationId, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

            var locationRDTOs = new List<LocationRDTO>();
            foreach (var location in LayoutLocations.Select(request.WarehouseId, result.Locations))
            {
                var materialSubLotRDTOs = (location.materialSubLots ?? new List<MaterialSubLot>())
                    .Select(x => new MaterialSubLotRDTO(subLotId: x.materialSubLotId,
                                                        existingQuantity: x.existingQuantity,
                                                        storagePercentage: Math.Min(x.GetStoragePercentage(location), 1.0),
                                                        locationId: location.locationId,
                                                        lotNumber: x.lotNumber))
                    .ToList();

                var receiptSubLotRDTOs = new List<ReceiptSubLotLayoutRDTO>();
                if (subLotsByLocation.TryGetValue(location.locationId, out var subLots))
                {
                    receiptSubLotRDTOs = subLots.Select(x =>
                    {
                        var material = x.SubLot.GetMaterial();
                        return new ReceiptSubLotLayoutRDTO(receiptSublotId: x.SubLot.receiptSublotId,
                                                           materialId: x.SubLot.GetMaterialId(),
                                                           materialName: x.SubLot.GetMaterialName(),
                                                           lotNumber: x.SubLot.receiptLotId,
                                                           importedQuantity: x.SubLot.importedQuantity,
                                                           locationId: x.SubLot.locationId,
                                                           storagePercentage: x.StoragePercentage,
                                                           storageLevel: material is not null ? material.GetLimitStorageLevel() : 0);
                    }).ToList();
                }

                locationRDTOs.Add(new LocationRDTO(locationId: location.locationId,
                                                   materialSubLots: materialSubLotRDTOs,
                                                   receiptSubLots: receiptSubLotRDTOs));
            }

            return locationRDTOs;
        }
    }
}
