using WMS.SLAP.Algorithm.Algorithm.Core;

namespace WMS.SLAP.Algorithm.Domain.InterfaceRepositories.IScheduling
{
    public interface IReceiptSchedulingRepository
    {
        Task<ReceiptAllocationResult> Execute(string warehouseId, AlgorithmType algorithmType);
    }
}
