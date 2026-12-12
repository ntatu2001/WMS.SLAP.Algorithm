using System.Diagnostics;
using WMS.SLAP.Algorithm.Algorithm.Allocation;
using WMS.SLAP.Algorithm.Algorithm.Core;
using Xunit.Abstractions;

namespace WMS.SLAP.Algorithm.Tests.Benchmarks
{
    /// <summary>
    /// Timing of the receipt allocation for every algorithm on the same scenarios as the legacy
    /// baseline (commit d62581e). Runs only when SLAP_BENCHMARK=1.
    /// </summary>
    public class AllocationBenchmark
    {
        private readonly ITestOutputHelper _output;

        public AllocationBenchmark(ITestOutputHelper output) => _output = output;

        [Theory]
        [Trait("Category", "Benchmark")]
        [InlineData(4, 10, 5, 3)]     // N = 200 locations, k = 3 sublots
        [InlineData(4, 10, 5, 20)]    // N = 200, k = 20
        [InlineData(10, 20, 5, 3)]    // N = 1000, k = 3
        [InlineData(10, 20, 5, 20)]   // N = 1000, k = 20
        [InlineData(10, 20, 5, 100)]  // N = 1000, k = 100
        [InlineData(20, 50, 5, 100)]  // N = 5000, k = 100
        public void Allocation(int racks, int columns, int levels, int subLots)
        {
            if (Environment.GetEnvironmentVariable("SLAP_BENCHMARK") != "1")
                return;

            double? optimum = null;
            foreach (var algorithm in new[] { AlgorithmType.Optimal, AlgorithmType.TabuSearch, AlgorithmType.GeneticAlgorithm, AlgorithmType.DifferentialEvolution })
            {
                var builder = BenchmarkScenarios.Build(racks, columns, levels, subLots);
                var service = new ReceiptAllocationService(new AlgorithmOptions { Seed = 1 });

                var sw = Stopwatch.StartNew();
                var result = service.Allocate(builder.Warehouse, builder.ReceiptLots, algorithm);
                sw.Stop();

                optimum ??= result.ObjectiveValue;
                var overfilled = builder.Warehouse.locations.Count(l => l.GetReceiptAndMaterialStoragePercentage() > 1.0 + 1e-9);
                var gap = optimum > 0 ? (result.ObjectiveValue - optimum.Value) / optimum.Value : 0;

                _output.WriteLine($"NEW {algorithm,-22} N={builder.Warehouse.locations.Count,5} k={subLots,3} " +
                                  $"time={sw.Elapsed.TotalSeconds,8:F3}s assigned={result.Allocated.Count} unallocated={result.Unallocated.Count} " +
                                  $"objective={result.ObjectiveValue,10:F2} gapToOptimal={gap,7:P2} overfilledLocations={overfilled}");
            }
        }
    }
}
