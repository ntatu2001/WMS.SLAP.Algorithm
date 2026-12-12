using WMS.SLAP.Algorithm.Algorithm.Allocation;
using WMS.SLAP.Algorithm.Algorithm.Core;
using WMS.SLAP.Algorithm.Application.Queries;
using WMS.SLAP.Algorithm.Domain.Exceptions;

namespace WMS.SLAP.Algorithm.Tests.Application
{
    /// <summary>
    /// The endpoints keep returning a plain array, so an incomplete allocation must become an error
    /// that names the lots that were not allocated.
    /// </summary>
    public class SchedulingResultGuardTests
    {
        private const double Full = BenchmarkScenarios.UnitsPerLocation;

        private static ReceiptAllocationResult AllocateReceipt(TestWarehouseBuilder builder) =>
            new ReceiptAllocationService(ProblemFactory.FastOptions()).Allocate(builder.Warehouse, builder.ReceiptLots, AlgorithmType.Optimal);

        private static IssueAllocationResult AllocateIssue(TestWarehouseBuilder builder) =>
            new IssueAllocationService().Allocate(builder.Warehouse.warehouseId, builder.IssueLots, builder.Warehouse.locations);

        [Fact]
        public void Complete_receipt_allocation_passes()
        {
            var builder = new TestWarehouseBuilder().WithLocations(1, 2, 2);
            builder.AddReceiptLot("L1", builder.AddMaterial("M"), 2 * Full);

            SchedulingResultGuard.EnsureComplete(AllocateReceipt(builder));
        }

        [Fact]
        public void Receipt_without_enough_locations_fails_and_names_the_lots()
        {
            var builder = new TestWarehouseBuilder().WithLocations(1, 2, 2);
            // Fast movers (higher Tp) get the 4 locations; the slow lot's sublots are left over.
            builder.AddReceiptLot("L-FAST", builder.AddMaterial("A", tp: 90), 3 * Full);
            builder.AddReceiptLot("L-SLOW", builder.AddMaterial("B", tp: 1), 3 * Full);

            var ex = Assert.Throws<SchedulingException>(() => SchedulingResultGuard.EnsureComplete(AllocateReceipt(builder)));

            Assert.Equal(SchedulingResultGuard.ReceiptIncompleteCode, ex.Code);
            Assert.Contains("L-SLOW - Material B", ex.Message);
            Assert.Contains("Không đủ vị trí trống", ex.Message);
            Assert.DoesNotContain("L-FAST", ex.Message);

            var lot = Assert.Single(Assert.IsAssignableFrom<IReadOnlyList<UnallocatedLotDetail>>(ex.Detail));
            Assert.Equal("L-SLOW", lot.LotId);
            Assert.Equal(3, lot.TotalSubLots);
            Assert.Equal(2, lot.UnallocatedSubLots);
        }

        [Fact]
        public void Receipt_with_an_invalid_lot_fails_with_its_reason()
        {
            var builder = new TestWarehouseBuilder().WithLocations(2, 3, 3);
            builder.AddReceiptLot("L-GOOD", builder.AddMaterial("GOOD"), Full);
            builder.AddReceiptLot("L-NO-LEVEL", builder.AddMaterial("NO-LEVEL", storageLevel: null), 50);

            var ex = Assert.Throws<SchedulingException>(() => SchedulingResultGuard.EnsureComplete(AllocateReceipt(builder)));

            Assert.Contains("L-NO-LEVEL", ex.Message);
            Assert.Contains("StorageLevel", ex.Message);
        }

        [Fact]
        public void No_pending_receipt_lots_is_an_error()
        {
            var ex = Assert.Throws<SchedulingException>(() =>
                SchedulingResultGuard.EnsureComplete(AllocateReceipt(new TestWarehouseBuilder().WithLocations(1, 1, 1))));

            Assert.Equal(SchedulingResultGuard.NoPendingLotsCode, ex.Code);
        }

        [Fact]
        public void Issue_with_insufficient_stock_fails_and_names_the_lots()
        {
            var builder = new TestWarehouseBuilder().WithLocations(1, 2, 1);
            var lot = builder.AddMaterialLot("LOT", builder.AddMaterial("M"));
            builder.AddStock(lot, builder.GetLocation("WH.1.1.1.1"), 100);
            builder.AddIssueLot("EARLIER", lot, 60, new DateTime(2026, 3, 1));
            builder.AddIssueLot("LATER", lot, 70, new DateTime(2026, 3, 2));

            var ex = Assert.Throws<SchedulingException>(() => SchedulingResultGuard.EnsureComplete(AllocateIssue(builder)));

            Assert.Equal(SchedulingResultGuard.IssueIncompleteCode, ex.Code);
            Assert.Contains("LATER - Material M", ex.Message);
            Assert.Contains("thiếu 30", ex.Message);
            Assert.DoesNotContain("EARLIER", ex.Message);
        }

        [Fact]
        public void Complete_issue_allocation_passes()
        {
            var builder = new TestWarehouseBuilder().WithLocations(1, 2, 1);
            var lot = builder.AddMaterialLot("LOT", builder.AddMaterial("M"));
            builder.AddStock(lot, builder.GetLocation("WH.1.1.1.1"), 100);
            builder.AddIssueLot("I1", lot, 60);

            SchedulingResultGuard.EnsureComplete(AllocateIssue(builder));
        }
    }
}
