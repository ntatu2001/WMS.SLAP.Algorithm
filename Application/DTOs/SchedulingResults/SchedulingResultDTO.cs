using WMS.SLAP.Algorithm.Algorithm.Core;

namespace WMS.SLAP.Algorithm.Application.DTOs.SchedulingResults
{
    /// <summary>
    /// Response of the scheduling endpoints: the allocated items plus everything that could not be
    /// allocated, with the reason, so a partial allocation is never silent.
    /// </summary>
    public class SchedulingResultDTO<T>
    {
        public IEnumerable<T> Items { get; set; } = Enumerable.Empty<T>();
        public IEnumerable<UnallocatedItemDTO> Unallocated { get; set; } = Enumerable.Empty<UnallocatedItemDTO>();

        /// <summary>Algorithm used (receipt scheduling only).</summary>
        public string? Algorithm { get; set; }

        /// <summary>Total movement ratio x distance of the allocation (receipt scheduling only).</summary>
        public double? ObjectiveValue { get; set; }

        public long ElapsedMilliseconds { get; set; }
        public string? Message { get; set; }

        public static SchedulingResultDTO<T> From(ReceiptAllocationResult result, IEnumerable<T> items) => new()
        {
            Items = items,
            Unallocated = result.Unallocated.Select(UnallocatedItemDTO.From).ToList(),
            Algorithm = result.Algorithm.ToString(),
            ObjectiveValue = Math.Round(result.ObjectiveValue, 4),
            ElapsedMilliseconds = result.ElapsedMilliseconds,
            Message = result.Message
        };

        public static SchedulingResultDTO<T> From(IssueAllocationResult result, IEnumerable<T> items) => new()
        {
            Items = items,
            Unallocated = result.Unallocated.Select(UnallocatedItemDTO.From).ToList(),
            ElapsedMilliseconds = result.ElapsedMilliseconds,
            Message = result.Message
        };
    }

    public class UnallocatedItemDTO
    {
        /// <summary>Empty when the whole lot was rejected before being split into sublots.</summary>
        public string SubLotId { get; set; } = string.Empty;
        public string LotId { get; set; } = string.Empty;
        public string MaterialId { get; set; } = string.Empty;
        public double Quantity { get; set; }
        public string Reason { get; set; } = string.Empty;

        public static UnallocatedItemDTO From(UnallocatedItem item) => new()
        {
            SubLotId = item.SubLotId,
            LotId = item.LotId,
            MaterialId = item.MaterialId,
            Quantity = item.Quantity,
            Reason = item.Reason
        };
    }
}
