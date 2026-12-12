using System.Diagnostics;
using WMS.SLAP.Algorithm.Algorithm.DifferentialEvolutions;
using WMS.SLAP.Algorithm.Algorithm.GeneticAlgorithms;
using WMS.SLAP.Algorithm.Algorithm.Helpers;
using WMS.SLAP.Algorithm.Algorithm.ObjectValue;
using Xunit.Abstractions;
using LegacyTabuSearch = WMS.SLAP.Algorithm.Algorithm.TabuSearch.TabuSearch;

namespace WMS.SLAP.Algorithm.Tests.Benchmarks
{
    /// <summary>
    /// Baseline timing of the ORIGINAL receipt pipeline (before the rewrite), replicating the steps of
    /// ReceiptSchedulingRepository.Execute without the database. Runs only when SLAP_BENCHMARK=1.
    /// </summary>
    public class LegacyBaselineBenchmark
    {
        private readonly ITestOutputHelper _output;

        public LegacyBaselineBenchmark(ITestOutputHelper output) => _output = output;

        [Theory]
        [Trait("Category", "Benchmark")]
        [InlineData(4, 10, 5, 3)]    // N = 200 locations, k = 3 sublots
        [InlineData(4, 10, 5, 20)]   // N = 200, k = 20
        [InlineData(10, 20, 5, 3)]   // N = 1000, k = 3
        public void LegacyPipeline(int racks, int columns, int levels, int subLots)
        {
            if (Environment.GetEnvironmentVariable("SLAP_BENCHMARK") != "1")
                return;

            foreach (AlgorithmType algorithm in new[] { AlgorithmType.TabuSearch, AlgorithmType.GeneticAlgorithm, AlgorithmType.DifferentialEvolution })
            {
                var builder = BenchmarkScenarios.Build(racks, columns, levels, subLots);
                var sw = Stopwatch.StartNew();
                var results = RunLegacy(builder, algorithm);
                sw.Stop();

                var overfilled = results.Select(r => r.SubLot.location).Distinct()
                    .Count(l => l.GetReceiptAndMaterialStoragePercentage() > 1.0 + 1e-9);

                _output.WriteLine($"LEGACY {algorithm,-22} N={builder.Warehouse.locations.Count,5} k={subLots,3} " +
                                  $"time={sw.Elapsed.TotalSeconds,8:F2}s assigned={results.Count} overfilledLocations={overfilled}");
            }
        }

        private static List<(ReceiptSublot SubLot, double StoragePercentage)> RunLegacy(TestWarehouseBuilder builder, AlgorithmType algorithm)
        {
            var receiptLots = builder.ReceiptLots;
            var warehouse = builder.Warehouse;

            List<ReceiptSublot> subLots;
            using (var splitter = new ReceiptLotSplitter(receiptLots, warehouse))
                subLots = splitter.GetReceiptSubLots().ToList();

            foreach (var group in subLots.GroupBy(x => x.receiptLotId))
                foreach (var subLot in group)
                    subLot.GetMaterial()?.UpdateNumberOfStorageLocations(group.Count());

            subLots = subLots.OrderByDescending(s => s.GetMaterial()?.GetMovementRatio() ?? 0.0).ToList();

            var maxLevel = receiptLots.Max(l => l.material?.GetLimitStorageLevel() ?? 0);
            var available = warehouse.locations
                .Where(l => l.GetCurrentStoragePercentage() < 1.0 && l.GetStorageLevel() <= maxLevel)
                .ToList();
            ConstraintsChecking.SetPenaltyCoefficientValues(available);

            List<Location> optimal = algorithm switch
            {
                AlgorithmType.TabuSearch => new LegacyTabuSearch(subLots, available).Implement(),
                AlgorithmType.GeneticAlgorithm => new GeneticAlgorithms(subLots, available).Implement(),
                _ => new DESolver().Implement(subLots, available),
            };

            return new ReceiptSublotReallocation().Reallocate(optimal, subLots) ?? new();
        }
    }
}
