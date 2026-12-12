using WMS.SLAP.Algorithm.Algorithm.Core;

namespace WMS.SLAP.Algorithm.Tests.Algorithm
{
    public class SolverTests
    {
        public static IEnumerable<object[]> AllAlgorithms() =>
            Enum.GetValues<AlgorithmType>().Select(a => new object[] { a });

        [Theory]
        [MemberData(nameof(AllAlgorithms))]
        public void Every_solver_returns_a_valid_solution_on_random_instances(AlgorithmType algorithm)
        {
            for (int seed = 1; seed <= 25; seed++)
            {
                var problem = ProblemFactory.FromBuilder(ProblemFactory.RandomSmallWarehouse(seed, racks: 3, columns: 3, levels: 3, lots: 4));
                var result = SlapSolverFactory.Create(algorithm).Solve(problem, ProblemFactory.FastOptions(seed));

                problem.EnsureValid(result.LocationOf); // distinct locations, level and volume respected
                Assert.Equal(problem.AssignedCost(result.LocationOf), result.ObjectiveValue, 6);
            }
        }

        [Fact]
        public void Hungarian_matches_brute_force_optimum()
        {
            for (int seed = 1; seed <= 40; seed++)
            {
                var problem = ProblemFactory.FromBuilder(ProblemFactory.RandomSmallWarehouse(seed));
                if (problem.SubLotCount > 5)
                    continue; // keep brute force small

                var result = SlapSolverFactory.Create(AlgorithmType.Optimal).Solve(problem, ProblemFactory.FastOptions());

                Assert.Equal(BruteForceOptimum(problem), problem.Evaluate(result.LocationOf), 6);
            }
        }

        [Theory]
        [InlineData(AlgorithmType.TabuSearch)]
        [InlineData(AlgorithmType.GeneticAlgorithm)]
        [InlineData(AlgorithmType.DifferentialEvolution)]
        public void Metaheuristics_are_never_worse_than_the_greedy_start(AlgorithmType algorithm)
        {
            for (int seed = 1; seed <= 15; seed++)
            {
                var problem = ProblemFactory.FromBuilder(BenchmarkScenarios.Build(3, 6, 4, subLotCount: 12, seed: seed));
                var greedy = problem.Evaluate(problem.CreateGreedySolution());
                var result = SlapSolverFactory.Create(algorithm).Solve(problem, ProblemFactory.FastOptions(seed));

                Assert.True(problem.Evaluate(result.LocationOf) <= greedy + 1e-9,
                    $"{algorithm} seed {seed}: {problem.Evaluate(result.LocationOf)} > greedy {greedy}");
            }
        }

        [Fact]
        public void Metaheuristics_reach_the_optimum_on_a_medium_instance()
        {
            var problem = ProblemFactory.FromBuilder(BenchmarkScenarios.Build(4, 10, 5, subLotCount: 20));
            var optimum = SlapSolverFactory.Create(AlgorithmType.Optimal).Solve(problem, ProblemFactory.FastOptions()).ObjectiveValue;

            foreach (var algorithm in new[] { AlgorithmType.TabuSearch, AlgorithmType.GeneticAlgorithm, AlgorithmType.DifferentialEvolution })
            {
                var value = SlapSolverFactory.Create(algorithm).Solve(problem, ProblemFactory.FastOptions()).ObjectiveValue;
                // Within 1% of the exact optimum.
                Assert.True(value <= optimum * 1.01 + 1e-9, $"{algorithm}: {value} vs optimum {optimum}");
            }
        }

        [Fact]
        public void Solvers_leave_sublots_unassigned_instead_of_overfilling_when_space_runs_out()
        {
            // 4 empty locations, 6 full-location sublots.
            var builder = new TestWarehouseBuilder().WithLocations(1, 2, 2);
            var material = builder.AddMaterial("M", storageLevel: 2);
            builder.AddReceiptLot("L", material, 6 * BenchmarkScenarios.UnitsPerLocation);
            var problem = ProblemFactory.FromBuilder(builder);

            foreach (var algorithm in Enum.GetValues<AlgorithmType>())
            {
                var result = SlapSolverFactory.Create(algorithm).Solve(problem, ProblemFactory.FastOptions());
                problem.EnsureValid(result.LocationOf);
                Assert.Equal(4, result.LocationOf.Count(j => j != AssignmentProblem.Unassigned));
            }
        }

        [Theory]
        [InlineData(1, 1, 3)]   // pool of 3: exhaustive search
        [InlineData(1, 3, 2)]   // pool of 6: smallest pool the evolutionary operators handle
        [InlineData(2, 2, 2)]   // pool of 8
        public void Small_pools_work_for_every_solver(int racks, int columns, int levels)
        {
            var builder = new TestWarehouseBuilder().WithLocations(racks, columns, levels);
            builder.AddReceiptLot("L", builder.AddMaterial("M", storageLevel: levels), 10 * BenchmarkScenarios.UnitsPerLocation);
            var problem = ProblemFactory.FromBuilder(builder);
            var optimum = problem.Evaluate(SlapSolverFactory.Create(AlgorithmType.Optimal).Solve(problem, ProblemFactory.FastOptions()).LocationOf);

            foreach (var algorithm in Enum.GetValues<AlgorithmType>())
            {
                var result = SlapSolverFactory.Create(algorithm).Solve(problem, ProblemFactory.FastOptions());
                problem.EnsureValid(result.LocationOf);
                Assert.Equal(builder.Warehouse.locations.Count, result.LocationOf.Count(j => j != AssignmentProblem.Unassigned));
                Assert.True(problem.Evaluate(result.LocationOf) <= optimum * 1.01 + 1e-9, $"{algorithm} far from optimum");
            }
        }

        [Fact]
        public void Concurrent_runs_do_not_interfere()
        {
            // The old code kept penalty coefficients, tabu length and the Random in static fields.
            var problems = Enumerable.Range(1, 8)
                .Select(seed => ProblemFactory.FromBuilder(BenchmarkScenarios.Build(3, 8, 4, subLotCount: 10, seed: seed)))
                .ToArray();

            foreach (var algorithm in Enum.GetValues<AlgorithmType>())
            {
                var sequential = problems.Select(p => SlapSolverFactory.Create(algorithm).Solve(p, ProblemFactory.FastOptions(7)).LocationOf).ToArray();
                var parallel = new int[problems.Length][];
                Parallel.For(0, problems.Length, i =>
                    parallel[i] = SlapSolverFactory.Create(algorithm).Solve(problems[i], ProblemFactory.FastOptions(7)).LocationOf);

                for (int i = 0; i < problems.Length; i++)
                {
                    problems[i].EnsureValid(parallel[i]);
                    if (algorithm is AlgorithmType.Optimal or AlgorithmType.TabuSearch or AlgorithmType.DifferentialEvolution)
                        Assert.Equal(sequential[i], parallel[i]); // deterministic with a fixed seed
                }
            }
        }

        [Fact]
        public void Every_permutation_decodes_to_a_valid_solution()
        {
            var random = new Random(3);
            var problem = ProblemFactory.FromBuilder(BenchmarkScenarios.Build(3, 5, 4, subLotCount: 9));
            for (int run = 0; run < 200; run++)
            {
                var order = Enumerable.Range(0, problem.CandidatePool.Length).ToArray();
                random.Shuffle(order);
                problem.EnsureValid(problem.DecodePermutation(order));
            }

            // The greedy solution survives an encode/decode round trip (used to seed GA and DE).
            var greedy = problem.CreateGreedySolution();
            Assert.Equal(greedy, problem.DecodePermutation(problem.EncodeAsPermutation(greedy, random)));
        }

        private static double BruteForceOptimum(AssignmentProblem problem)
        {
            double best = double.PositiveInfinity;
            var current = new int[problem.SubLotCount];
            var used = new bool[problem.LocationCount];

            void Search(int i)
            {
                if (i == problem.SubLotCount)
                {
                    best = Math.Min(best, problem.Evaluate(current));
                    return;
                }

                current[i] = AssignmentProblem.Unassigned;
                Search(i + 1);

                for (int j = 0; j < problem.LocationCount; j++)
                {
                    if (used[j] || !problem.IsFeasible(i, j))
                        continue;

                    used[j] = true;
                    current[i] = j;
                    Search(i + 1);
                    used[j] = false;
                }
            }

            Search(0);
            return best;
        }
    }
}
