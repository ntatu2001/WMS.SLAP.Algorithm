using WMS.SLAP.Algorithm.Algorithm.Core;
using WMS.SLAP.Algorithm.Domain.Exceptions;

namespace WMS.SLAP.Algorithm.Application.Queries
{
    /// <summary>
    /// The scheduling endpoints keep their original response (a plain array), so an allocation is
    /// returned only when it is complete. Anything left unallocated becomes a <see cref="SchedulingException"/>
    /// (HTTP 400) that names the lots that could not be allocated and why.
    /// </summary>
    public static class SchedulingResultGuard
    {
        public const string NoPendingLotsCode = "NoPendingLots";
        public const string ReceiptIncompleteCode = "ReceiptAllocationIncomplete";
        public const string IssueIncompleteCode = "IssueAllocationIncomplete";

        public static void EnsureComplete(ReceiptAllocationResult result)
        {
            if (result.Unallocated.Count == 0)
            {
                if (result.Allocated.Count == 0)
                    throw new SchedulingException(NoPendingLotsCode, "Không có lô nhập kho nào đang chờ phân bổ.");
                return;
            }

            var allocatedPerLot = result.Allocated
                .GroupBy(x => x.SubLot.receiptLotId)
                .ToDictionary(g => g.Key, g => g.Count());

            var lots = Summarize(result.Unallocated, lotId => allocatedPerLot.GetValueOrDefault(lotId));
            throw new SchedulingException(ReceiptIncompleteCode,
                BuildMessage("Không đủ vị trí lưu kho để phân bổ", "lô nhập kho", lots), lots);
        }

        public static void EnsureComplete(IssueAllocationResult result)
        {
            if (result.Unallocated.Count == 0)
            {
                if (result.Allocated.Count == 0)
                    throw new SchedulingException(NoPendingLotsCode, "Không có lô xuất kho nào đang chờ phân bổ.");
                return;
            }

            // Issue lots are allocated all-or-nothing, so an unallocated lot has no allocated sublots.
            var lots = Summarize(result.Unallocated, _ => 0);
            throw new SchedulingException(IssueIncompleteCode,
                BuildMessage("Không đủ hàng tồn tại vị trí lấy hàng để phân bổ", "lô xuất kho", lots), lots);
        }

        private static List<UnallocatedLotDetail> Summarize(IEnumerable<UnallocatedItem> items, Func<string, int> allocatedSubLots)
        {
            return items
                .GroupBy(x => x.LotId)
                .Select(g =>
                {
                    var first = g.First();
                    // Lots rejected before splitting have one item without a sublot id.
                    int unallocatedSubLots = g.Count(x => !string.IsNullOrEmpty(x.SubLotId));
                    int allocated = allocatedSubLots(g.Key);
                    return new UnallocatedLotDetail(
                        LotId: g.Key,
                        MaterialId: first.MaterialId,
                        MaterialName: first.MaterialName,
                        UnallocatedQuantity: g.Sum(x => x.Quantity),
                        UnallocatedSubLots: unallocatedSubLots,
                        TotalSubLots: unallocatedSubLots + allocated,
                        Reasons: g.Select(x => x.Reason).Distinct().ToList());
                })
                .OrderBy(x => x.LotId, StringComparer.Ordinal)
                .ToList();
        }

        private static string BuildMessage(string title, string lotKind, IReadOnlyList<UnallocatedLotDetail> lots)
        {
            var names = string.Join(", ", lots.Select(DisplayName));
            var details = string.Join(" ", lots.Select(lot =>
            {
                var part = lot.UnallocatedSubLots > 0
                    ? $" ({lot.UnallocatedSubLots}/{lot.TotalSubLots} sublot, số lượng {lot.UnallocatedQuantity})"
                    : $" (số lượng {lot.UnallocatedQuantity})";
                return $"Lô {DisplayName(lot)}{part}: {string.Join(" ", lot.Reasons)}";
            }));

            return $"{title} cho {lots.Count} {lotKind}: {names}. {details}";
        }

        private static string DisplayName(UnallocatedLotDetail lot)
        {
            var material = !string.IsNullOrWhiteSpace(lot.MaterialName) ? lot.MaterialName : lot.MaterialId;
            return string.IsNullOrWhiteSpace(material) ? lot.LotId : $"{lot.LotId} - {material}";
        }
    }

    /// <summary>One lot that could not be (fully) allocated, returned in the error's Detail.</summary>
    public record UnallocatedLotDetail(string LotId, string MaterialId, string MaterialName, double UnallocatedQuantity,
                                       int UnallocatedSubLots, int TotalSubLots, IReadOnlyList<string> Reasons);
}
