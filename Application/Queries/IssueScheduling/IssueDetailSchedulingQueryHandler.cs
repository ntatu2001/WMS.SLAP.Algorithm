using WMS.SLAP.Algorithm.Application.DTOs.IssueResults;
using WMS.SLAP.Algorithm.Application.DTOs.SchedulingResults;

namespace WMS.SLAP.Algorithm.Application.Queries.IssueScheduling
{
    public class IssueDetailSchedulingQueryHandler : IRequestHandler<IssueDetailSchedulingQuery, SchedulingResultDTO<IssueSubLotDetailIDTO>>
    {
        private readonly IIssueSchedulingRepository _schedulingRepository;

        public IssueDetailSchedulingQueryHandler(IIssueSchedulingRepository schedulingRepository)
        {
            _schedulingRepository = schedulingRepository;
        }

        public async Task<SchedulingResultDTO<IssueSubLotDetailIDTO>> Handle(IssueDetailSchedulingQuery request, CancellationToken cancellationToken)
        {
            var result = await _schedulingRepository.Execute(request.WarehouseId);

            var items = result.Allocated.Select(x => new IssueSubLotDetailIDTO(issueSublotId: x.SubLot.issueSublotId,
                                                                               materialId: x.SubLot.GetMaterialId(),
                                                                               materialName: x.SubLot.GetMaterialName(),
                                                                               requestedQuantity: x.SubLot.requestedQuantity,
                                                                               storagePercentage: Math.Min(x.StoragePercentage, 1.0),
                                                                               locationId: x.SubLot.GetLocationId(),
                                                                               materialSubLotId: x.SubLot.sublotId,
                                                                               lotNumber: x.SubLot.GetLotNumber(),
                                                                               issueLotId: x.SubLot.GetIssueLotId()))
                                        .ToList();

            return SchedulingResultDTO<IssueSubLotDetailIDTO>.From(result, items);
        }
    }
}
