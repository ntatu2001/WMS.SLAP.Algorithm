using WMS.SLAP.Algorithm.Application.DTOs.IssueResults;
using WMS.SLAP.Algorithm.Application.DTOs.SchedulingResults;

namespace WMS.SLAP.Algorithm.Application.Queries.IssueScheduling
{
    public class IssueLayoutSchedulingQueryHandler : IRequestHandler<IssueLayoutSchedulingQuery, SchedulingResultDTO<LocationIDTO>>
    {
        private readonly IIssueSchedulingRepository _schedulingRepository;

        public IssueLayoutSchedulingQueryHandler(IIssueSchedulingRepository schedulingRepository)
        {
            _schedulingRepository = schedulingRepository;
        }

        public async Task<SchedulingResultDTO<LocationIDTO>> Handle(IssueLayoutSchedulingQuery request, CancellationToken cancellationToken)
        {
            // The scheduling run already loaded the warehouse locations with their stock: reuse them.
            var result = await _schedulingRepository.Execute(request.WarehouseId);

            var subLotsByLocation = result.Allocated
                .GroupBy(x => x.SubLot.GetLocationId(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

            // Quantity picked from each stock sublot. Keyed by sublot id: keying by lot number counted
            // a pick twice when one location held two sublots of the same lot.
            var pickedBySubLot = result.Allocated
                .GroupBy(x => x.SubLot.sublotId)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.SubLot.requestedQuantity));

            var locationIDTOs = new List<LocationIDTO>();
            foreach (var location in LayoutLocations.Select(request.WarehouseId, result.Locations))
            {
                var issueSubLotIDTOs = new List<IssueSubLotLayoutIDTO>();
                if (subLotsByLocation.TryGetValue(location.locationId, out var issueSubLots))
                {
                    issueSubLotIDTOs = issueSubLots.Select(x => new IssueSubLotLayoutIDTO(issueSublotId: x.SubLot.issueSublotId,
                                                                                          lotNumber: x.SubLot.GetLotNumber(),
                                                                                          requestedQuantity: x.SubLot.requestedQuantity,
                                                                                          locationId: x.SubLot.GetLocationId(),
                                                                                          storagePercentage: Math.Min(x.StoragePercentage, 1.0)))
                                                   .ToList();
                }

                var materialSubLotIDTOs = new List<MaterialSubLotIDTO>();
                foreach (var materialSublot in location.materialSubLots ?? new List<MaterialSubLot>())
                {
                    // Remaining stock after picking, without changing the tracked entity.
                    var picked = pickedBySubLot.TryGetValue(materialSublot.materialSubLotId, out var quantity) ? quantity : 0;
                    var remaining = materialSublot.existingQuantity - picked;
                    if (remaining <= 0)
                        continue;

                    // Same rounding as MaterialSubLot.GetSublotVolume: a started packet takes a whole packet's space.
                    var material = materialSublot.GetMaterial();
                    var packetSize = material?.GetPacketSize() ?? 0;
                    var remainingVolume = packetSize > 0 ? material!.GetPacketVolume() * Math.Ceiling(remaining / packetSize) : 0;
                    var locationVolume = location.GetLocationVolume();
                    var storagePercent = locationVolume > 0 ? remainingVolume / locationVolume : 0;

                    materialSubLotIDTOs.Add(new MaterialSubLotIDTO(subLotId: materialSublot.materialSubLotId,
                                                                   existingQuantity: remaining,
                                                                   storagePercentage: Math.Min(storagePercent, 1.0),
                                                                   locationId: location.locationId,
                                                                   lotNumber: materialSublot.lotNumber));
                }

                locationIDTOs.Add(new LocationIDTO(locationId: location.locationId,
                                                   materialSubLots: materialSubLotIDTOs,
                                                   issueSubLots: issueSubLotIDTOs));
            }

            return SchedulingResultDTO<LocationIDTO>.From(result, locationIDTOs);
        }
    }
}
