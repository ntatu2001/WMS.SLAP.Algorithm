using WMS.SLAP.Algorithm.Algorithm.Core;

namespace WMS.SLAP.Algorithm.Domain.InterfaceRepositories.IScheduling
{
    public interface IIssueSchedulingRepository
    {
        Task<IssueAllocationResult> Execute(string warehouseId);
    }
}
