using WMS.SLAP.Algorithm.Algorithm.Allocation;
using WMS.SLAP.Algorithm.Algorithm.Core;
using WMS.SLAP.Algorithm.Algorithm.Helpers;

namespace WMS.SLAP.Algorithm.Tests.Support
{
    /// <summary>
    /// Builds an <see cref="AssignmentProblem"/> from a test warehouse the same way
    /// ReceiptAllocationService does (standard volume, split, movement ratio, priority order).
    /// </summary>
    public static class ProblemFactory
    {
        public static AssignmentProblem FromBuilder(TestWarehouseBuilder builder, int minCandidatesPerSubLot = 50)
        {
            var volume = ReceiptAllocationService.GetStandardLocationVolume(builder.Warehouse);
            var subLots = new ReceiptLotSplitter(builder.ReceiptLots, volume).GetReceiptSubLots().ToList();

            foreach (var group in subLots.GroupBy(s => s.GetMaterial()!.materialId))
                group.First().GetMaterial()!.UpdateNumberOfStorageLocations(group.Count());

            subLots = subLots.OrderByDescending(s => s.GetMaterial()!.GetMovementRatio()).ToList();
            return AssignmentProblem.Create(subLots, builder.Warehouse.locations, minCandidatesPerSubLot);
        }

        public static AlgorithmOptions FastOptions(int seed = 1) => new()
        {
            Seed = seed,
            TimeBudgetMilliseconds = 5000,
            MaxIterationsWithoutImprovement = 50,
            TabuMaxIterations = 300,
            GaMaxGenerations = 100,
            DeMaxGenerations = 100
        };

        /// <summary>
        /// Small random warehouse: a few locations, some partly filled, and lots of materials with
        /// different movement ratios and storage levels, so constraints actually bind.
        /// </summary>
        public static TestWarehouseBuilder RandomSmallWarehouse(int seed, int racks = 2, int columns = 2, int levels = 2, int lots = 3)
        {
            var random = new Random(seed);
            var builder = new TestWarehouseBuilder().WithLocations(racks, columns, levels);
            var stockMaterial = builder.AddMaterial("STOCK", storageLevel: levels);
            var stockLot = builder.AddMaterialLot("STOCK-LOT", stockMaterial);

            foreach (var location in builder.Warehouse.locations)
                if (random.NextDouble() < 0.4)
                    builder.AddStock(stockLot, location, 10 * random.Next(1, 12));

            for (int i = 0; i < lots; i++)
            {
                var material = builder.AddMaterial($"M{i}", storageLevel: random.Next(1, levels + 1), tp: random.Next(1, 100));
                builder.AddReceiptLot($"L{i}", material, 10 * random.Next(1, 20));
            }

            return builder;
        }
    }
}
