using WMS.SLAP.Algorithm.Algorithm.Allocation;
using WMS.SLAP.Algorithm.Algorithm.Core;

namespace WMS.SLAP.Algorithm.Tests.Allocation
{
    public class IssueAllocationServiceTests
    {
        private static IssueAllocationResult Allocate(TestWarehouseBuilder builder) =>
            new IssueAllocationService().Allocate(builder.Warehouse.warehouseId, builder.IssueLots, builder.Warehouse.locations);

        private static double PickedFor(IssueAllocationResult result, string issueLotId) =>
            result.Allocated.Where(x => x.SubLot.issueLotId == issueLotId).Sum(x => x.SubLot.requestedQuantity);

        [Fact]
        public void Picks_from_the_locations_nearest_the_io_point_first()
        {
            var builder = new TestWarehouseBuilder().WithLocations(2, 3, 1);
            var lot = builder.AddMaterialLot("LOT", builder.AddMaterial("M"));
            var far = builder.GetLocation("WH.2.1.3.1");
            var near = builder.GetLocation("WH.1.1.1.1");
            builder.AddStock(lot, far, 100);
            builder.AddStock(lot, near, 100);
            builder.AddIssueLot("I1", lot, 150);

            var result = Allocate(builder);

            Assert.Empty(result.Unallocated);
            Assert.Equal(new[] { (near.locationId, 100.0), (far.locationId, 50.0) },
                         result.Allocated.Select(x => (x.SubLot.GetLocationId(), x.SubLot.requestedQuantity)));
        }

        [Fact]
        public void Serves_competing_lots_first_come_first_served()
        {
            // I2: when two requests on one lot exceeded the stock together, both were rejected.
            var builder = new TestWarehouseBuilder().WithLocations(1, 2, 1);
            var lot = builder.AddMaterialLot("LOT", builder.AddMaterial("M"));
            builder.AddStock(lot, builder.GetLocation("WH.1.1.1.1"), 100);
            builder.AddIssueLot("LATER", lot, 70, new DateTime(2026, 3, 2));
            builder.AddIssueLot("EARLIER", lot, 60, new DateTime(2026, 3, 1));

            var result = Allocate(builder);

            Assert.Equal(60, PickedFor(result, "EARLIER"));
            Assert.Equal(0, PickedFor(result, "LATER"));
            var item = Assert.Single(result.Unallocated);
            Assert.Equal("LATER", item.LotId);
            Assert.Contains("thiếu 30", item.Reason);
        }

        [Fact]
        public void Does_not_partially_allocate_a_lot_with_insufficient_stock()
        {
            // I4: the old splitter picked whatever was there and reported nothing.
            var builder = new TestWarehouseBuilder().WithLocations(1, 2, 1);
            var lot = builder.AddMaterialLot("LOT", builder.AddMaterial("M"));
            builder.AddStock(lot, builder.GetLocation("WH.1.1.1.1"), 40);
            lot.existingQuantity = 500; // lot total out of sync with the sublots actually in stock
            builder.AddIssueLot("I1", lot, 100);

            var result = Allocate(builder);

            Assert.Empty(result.Allocated);
            Assert.Contains("thiếu 60", Assert.Single(result.Unallocated).Reason);
        }

        [Fact]
        public void Ignores_stock_in_other_warehouses_and_sublots_without_location()
        {
            // I3: sublots of other warehouses were picked; a null location threw NullReferenceException.
            var builder = new TestWarehouseBuilder().WithLocations(1, 2, 1);
            var lot = builder.AddMaterialLot("LOT", builder.AddMaterial("M"));
            builder.AddStock(lot, builder.GetLocation("WH.1.1.1.1"), 30);

            var otherWarehouse = new TestWarehouseBuilder("OTHER").WithLocations(1, 1, 1);
            builder.AddStock(lot, otherWarehouse.Warehouse.locations[0], 500);
            lot.subLots.Add(new MaterialSubLot("NO-LOCATION", LotStatus.Done, 500, UnitOfMeasure.None, "", lot.lotNumber) { materialLot = lot });

            builder.AddIssueLot("I1", lot, 30);
            builder.AddIssueLot("I2", lot, 10);

            var result = Allocate(builder);

            Assert.Equal(30, PickedFor(result, "I1"));
            Assert.All(result.Allocated, x => Assert.Equal("WH", x.SubLot.GetLocation()!.warehouseId));
            Assert.Equal("I2", Assert.Single(result.Unallocated).LotId);
        }

        [Fact]
        public void Reports_a_lot_without_material_lot_instead_of_crashing()
        {
            // I1: x.materialLot.lotNumber threw for every other lot when one had no material lot.
            var builder = new TestWarehouseBuilder().WithLocations(1, 2, 1);
            var lot = builder.AddMaterialLot("LOT", builder.AddMaterial("M"));
            builder.AddStock(lot, builder.GetLocation("WH.1.1.1.1"), 100);
            builder.AddIssueLot("BROKEN", null, 10);
            builder.AddIssueLot("OK", lot, 10);

            var result = Allocate(builder);

            Assert.Equal(10, PickedFor(result, "OK"));
            Assert.Equal("BROKEN", Assert.Single(result.Unallocated).LotId);
        }

        [Fact]
        public void Spreads_one_location_across_lots_without_double_counting()
        {
            var builder = new TestWarehouseBuilder().WithLocations(1, 1, 1);
            var lot = builder.AddMaterialLot("LOT", builder.AddMaterial("M"));
            builder.AddStock(lot, builder.GetLocation("WH.1.1.1.1"), 100);
            builder.AddIssueLot("A", lot, 50, new DateTime(2026, 1, 1));
            builder.AddIssueLot("B", lot, 50, new DateTime(2026, 1, 2));
            builder.AddIssueLot("C", lot, 1, new DateTime(2026, 1, 3));

            var result = Allocate(builder);

            Assert.Equal(50, PickedFor(result, "A"));
            Assert.Equal(50, PickedFor(result, "B"));
            Assert.Equal("C", Assert.Single(result.Unallocated).LotId);
        }

        [Fact]
        public void Returns_an_empty_result_with_a_message_when_nothing_is_pending()
        {
            var result = Allocate(new TestWarehouseBuilder().WithLocations(1, 1, 1));

            Assert.Empty(result.Allocated);
            Assert.False(string.IsNullOrEmpty(result.Message));
        }
    }
}
