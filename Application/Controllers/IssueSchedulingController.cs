using WMS.SLAP.Algorithm.Application.DTOs.IssueResults;
using WMS.SLAP.Algorithm.Application.DTOs.SchedulingResults;

namespace WMS.SLAP.Algorithm.Application.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class IssueSchedulingController : ControllerBase
    {
        private readonly IMediator _mediator;

        public IssueSchedulingController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet("GetIssueLayoutScheduling")]
        public async Task<SchedulingResultDTO<LocationIDTO>> GetIssueLayoutScheduling(string warehouseId = "BB01")
        {
            var query = new IssueLayoutSchedulingQuery(warehouseId);

            return await _mediator.Send(query);
        }

        [HttpGet("GetIssueDetailScheduling")]
        public async Task<SchedulingResultDTO<IssueSubLotDetailIDTO>> GetIssueDetailScheduling(string warehouseId = "BB01")
        {
            var query = new IssueDetailSchedulingQuery(warehouseId);

            return await _mediator.Send(query);
        }
    }
}
