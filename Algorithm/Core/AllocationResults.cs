namespace WMS.SLAP.Algorithm.Algorithm.Core
{
    /// <summary>
    /// A sublot or lot that could not be allocated, with the reason shown to the user.
    /// SubLotId is empty when the whole lot was rejected before it was split into sublots.
    /// </summary>
    public record UnallocatedItem(string SubLotId, string LotId, string MaterialId, double Quantity, string Reason,
                                  string MaterialName = "");

    /// <summary>
    /// Result of allocating storage locations to pending receipt lots.
    /// </summary>
    public class ReceiptAllocationResult
    {
        public List<(ReceiptSublot SubLot, double StoragePercentage)> Allocated { get; init; } = new();
        public List<UnallocatedItem> Unallocated { get; init; } = new();
        public AlgorithmType Algorithm { get; init; }

        /// <summary>Total movement ratio x distance of the final allocation.</summary>
        public double ObjectiveValue { get; init; }

        public long ElapsedMilliseconds { get; set; }
        public SolverDiagnostics? Diagnostics { get; init; }
        public string? Message { get; init; }

        /// <summary>The warehouse locations the allocation was computed on (with the new sublots attached).</summary>
        public IReadOnlyList<Location> Locations { get; init; } = Array.Empty<Location>();
    }

    /// <summary>
    /// Result of allocating picking locations to pending issue lots.
    /// </summary>
    public class IssueAllocationResult
    {
        public List<(IssueSublot SubLot, double StoragePercentage)> Allocated { get; init; } = new();
        public List<UnallocatedItem> Unallocated { get; init; } = new();
        public long ElapsedMilliseconds { get; set; }
        public string? Message { get; init; }
        public IReadOnlyList<Location> Locations { get; init; } = Array.Empty<Location>();
    }
}
