using WMS.SLAP.Algorithm.Algorithm.Allocation;
using WMS.SLAP.Algorithm.Algorithm.Core;
using WMS.SLAP.Algorithm.Domain.Exceptions;

namespace WMS.SLAP.Algorithm.Tests.Allocation
{
    public class ReceiptAllocationServiceTests
    {
        private const double Full = BenchmarkScenarios.UnitsPerLocation; // units filling one empty location

        private static ReceiptAllocationResult Allocate(TestWarehouseBuilder builder, AlgorithmType algorithm = AlgorithmType.Optimal) =>
            new ReceiptAllocationService(ProblemFactory.FastOptions()).Allocate(builder.Warehouse, builder.ReceiptLots, algorithm);

        /// <summary>Volume used by stock plus the newly allocated sublots, as a fraction of the location.</summary>
        private static double Fill(Location location) => location.GetReceiptAndMaterialStoragePercentage();

        public static IEnumerable<object[]> AllAlgorithms() =>
            Enum.GetValues<AlgorithmType>().Select(a => new object[] { a });

        [Theory]
        [MemberData(nameof(AllAlgorithms))]
        public void When_room_runs_out_the_slow_movers_are_left_out(AlgorithmType algorithm)
        {
            // A flat penalty per unassigned sublot made the solvers drop the fast movers, whose placement costs most.
            var builder = new TestWarehouseBuilder().WithLocations(1, 2, 2);
            builder.AddReceiptLot("L-FAST", builder.AddMaterial("FAST", tp: 90), 3 * Full);
            builder.AddReceiptLot("L-SLOW", builder.AddMaterial("SLOW", tp: 1), 3 * Full);

            var result = Allocate(builder, algorithm);

            Assert.Equal(4, result.Allocated.Count);
            Assert.Equal(3, result.Allocated.Count(x => x.SubLot.receiptLotId == "L-FAST"));
            Assert.All(result.Unallocated, u => Assert.Equal("L-SLOW", u.LotId));
        }

        [Theory]
        [MemberData(nameof(AllAlgorithms))]
        public void Never_overfills_partly_filled_locations(AlgorithmType algorithm)
        {
            // R2: before, full-location sublots were placed into partly filled locations (penalty only).
            var builder = BenchmarkScenarios.Build(3, 6, 3, subLotCount: 20);
            var result = Allocate(builder, algorithm);

            Assert.NotEmpty(result.Allocated);
            foreach (var location in builder.Warehouse.locations)
                Assert.True(Fill(location) <= 1.0 + 1e-9, $"{location.locationId} filled to {Fill(location):P1}");
        }

        [Theory]
        [MemberData(nameof(AllAlgorithms))]
        public void Respects_the_material_storage_level(AlgorithmType algorithm)
        {
            var builder = new TestWarehouseBuilder().WithLocations(2, 3, 4);
            var ground = builder.AddMaterial("GROUND", storageLevel: 1, tp: 90);
            var any = builder.AddMaterial("ANY", storageLevel: 4, tp: 10);
            builder.AddReceiptLot("L-GROUND", ground, 3 * Full);
            builder.AddReceiptLot("L-ANY", any, 3 * Full);

            var result = Allocate(builder, algorithm);

            Assert.Equal(6, result.Allocated.Count);
            Assert.All(result.Allocated.Where(x => x.SubLot.receiptLotId == "L-GROUND"),
                x => Assert.Equal(1, x.SubLot.location.GetStorageLevel()));
        }

        [Fact]
        public void Reports_sublots_that_do_not_fit_instead_of_dropping_them()
        {
            // R3: the old code silently cut the sublot list to the number of available locations.
            var builder = new TestWarehouseBuilder().WithLocations(1, 2, 2);
            var material = builder.AddMaterial("M", storageLevel: 2);
            builder.AddReceiptLot("L", material, 6 * Full);

            var result = Allocate(builder);

            Assert.Equal(4, result.Allocated.Count);
            Assert.Equal(2, result.Unallocated.Count);
            Assert.All(result.Unallocated, u => Assert.Contains("Không đủ vị trí trống", u.Reason));
            Assert.Equal(6, result.Allocated.Select(x => x.SubLot.receiptSublotId).Concat(result.Unallocated.Select(u => u.SubLotId)).Distinct().Count());
        }

        [Fact]
        public void Rejects_only_the_invalid_lots_and_allocates_the_rest()
        {
            // R7: one bad lot used to fail (or silently vanish from) the whole request.
            var builder = new TestWarehouseBuilder().WithLocations(2, 3, 3);
            var good = builder.AddMaterial("GOOD");
            var noPacketSize = builder.AddMaterial("NO-PACKET", packetSize: null);
            var noLevel = builder.AddMaterial("NO-LEVEL", storageLevel: null);
            builder.AddReceiptLot("L-GOOD", good, 2 * Full);
            builder.AddReceiptLot("L-UNKNOWN", null, 50, materialId: "DOES-NOT-EXIST");
            builder.AddReceiptLot("L-NO-PACKET", noPacketSize, 50);
            builder.AddReceiptLot("L-NO-LEVEL", noLevel, 50);

            var result = Allocate(builder);

            Assert.Equal(2, result.Allocated.Count);
            Assert.All(result.Allocated, x => Assert.Equal("L-GOOD", x.SubLot.receiptLotId));
            Assert.Contains(result.Unallocated, u => u.LotId == "L-UNKNOWN" && u.Reason.Contains("DOES-NOT-EXIST"));
            Assert.Contains(result.Unallocated, u => u.LotId == "L-NO-PACKET" && u.Reason.Contains("PacketSize"));
            Assert.Contains(result.Unallocated, u => u.LotId == "L-NO-LEVEL" && u.Reason.Contains("StorageLevel"));
        }

        [Fact]
        public void Reports_a_material_whose_level_limit_matches_no_location()
        {
            var builder = new TestWarehouseBuilder().WithLocations(1, 2, 2);
            // Level 1 locations are full: a level-1 material has nowhere to go.
            var stock = builder.AddMaterialLot("S", builder.AddMaterial("STOCK"));
            foreach (var location in builder.Warehouse.locations.Where(l => l.GetStorageLevel() == 1))
                builder.AddStock(stock, location, Full);

            builder.AddReceiptLot("L", builder.AddMaterial("LOW", storageLevel: 1), 40);

            var result = Allocate(builder);

            Assert.Empty(result.Allocated);
            var item = Assert.Single(result.Unallocated);
            Assert.Contains("tầng ≤ 1", item.Reason);
        }

        [Fact]
        public void Uses_the_most_common_location_volume_not_the_first_location()
        {
            // R6: the first location lacking dimensions made the whole warehouse "volume 0".
            var builder = new TestWarehouseBuilder();
            var broken = builder.AddLocation("WH.9.1.1.1", length: 0);
            builder.WithLocations(1, 3, 2);
            builder.AddReceiptLot("L", builder.AddMaterial("M"), 2 * Full);

            Assert.Equal(1.2, ReceiptAllocationService.GetStandardLocationVolume(builder.Warehouse), 6);

            var result = Allocate(builder);
            Assert.Equal(2, result.Allocated.Count);
            Assert.DoesNotContain(result.Allocated, x => ReferenceEquals(x.SubLot.location, broken));
        }

        [Fact]
        public void Throws_a_scheduling_error_when_no_location_has_dimensions()
        {
            var builder = new TestWarehouseBuilder();
            builder.AddLocation("WH.1.1.1.1", length: 0);
            builder.AddReceiptLot("L", builder.AddMaterial("M"), 10);

            var error = Assert.Throws<SchedulingException>(() => Allocate(builder));
            Assert.Equal("InvalidWarehouseConfiguration", error.Code);
        }

        [Fact]
        public void Counts_storage_locations_over_all_lots_of_a_material()
        {
            // R8: Sp was overwritten by the sublot count of the last lot of the material.
            var builder = new TestWarehouseBuilder().WithLocations(2, 4, 2);
            var material = builder.AddMaterial("M", tp: 60);
            builder.AddReceiptLot("L1", material, 3 * Full);
            builder.AddReceiptLot("L2", material, 1 * Full);

            Allocate(builder);

            Assert.Equal(60.0 / 4, material.GetMovementRatio(), 6);
        }

        [Fact]
        public void Genetic_algorithm_does_not_fail_on_large_objective_values()
        {
            // R1: fitness 1 - obj/(n*100000) went negative and GAF threw "fitness must be within 0.0 to 1.0".
            var builder = new TestWarehouseBuilder().WithLocations(4, 10, 4);
            builder.AddReceiptLot("L", builder.AddMaterial("HOT", tp: 5_000_000), 3 * Full);

            var result = Allocate(builder, AlgorithmType.GeneticAlgorithm);

            Assert.Equal(3, result.Allocated.Count);
        }

        [Fact]
        public void Consolidates_small_sublots_into_closer_locations_with_room()
        {
            // Two small remainders (30% each) should share the nearest location instead of using two.
            var builder = new TestWarehouseBuilder().WithLocations(1, 4, 1);
            var material = builder.AddMaterial("M");
            builder.AddReceiptLot("L1", material, 0.3 * Full);
            builder.AddReceiptLot("L2", material, 0.3 * Full);

            var result = Allocate(builder);

            Assert.Equal(2, result.Allocated.Count);
            Assert.Single(result.Allocated.Select(x => x.SubLot.locationId).Distinct());
        }

        [Fact]
        public void Returns_an_empty_result_with_a_message_when_nothing_is_pending()
        {
            var builder = new TestWarehouseBuilder().WithLocations(1, 2, 2);

            var result = Allocate(builder);

            Assert.Empty(result.Allocated);
            Assert.Empty(result.Unallocated);
            Assert.False(string.IsNullOrEmpty(result.Message));
        }
    }
}
