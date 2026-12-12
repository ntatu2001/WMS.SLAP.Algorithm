using WMS.SLAP.Algorithm.Algorithm.Core;
using GafPopulation = GAF.Population;

namespace WMS.SLAP.Algorithm.Algorithm.GeneticAlgorithms
{
    /// <summary>
    /// Genetic Algorithm (GAF library) over permutations of the candidate pool.
    ///
    /// A chromosome orders the pool locations; it decodes to an assignment with
    /// <see cref="AssignmentProblem.DecodePermutation"/>, so every chromosome is a valid solution and
    /// ordered crossover / swap mutation never create duplicates. The chromosome length is the pool
    /// size (a few times the number of sublots), not the number of locations in the warehouse.
    ///
    /// GAF requires fitness in [0, 1]; fitness = 1 / (1 + objective / scale) always is.
    /// </summary>
    public class GeneticSolver : ISlapSolver
    {
        public AlgorithmType Algorithm => AlgorithmType.GeneticAlgorithm;

        public SolverResult Solve(AssignmentProblem problem, AlgorithmOptions options)
        {
            var diagnostics = new SolverDiagnostics();
            var random = options.CreateRandom();
            int poolSize = problem.CandidatePool.Length;

            int[] best;
            if (problem.SubLotCount == 0 || poolSize <= PermutationSearch.ExhaustivePoolSize)
            {
                best = PermutationSearch.SolveExhaustively(problem, diagnostics);
            }
            else
            {
                best = Run(problem, options, random, diagnostics);
            }

            problem.EnsureValid(best);
            diagnostics.Stop();
            return new SolverResult(Algorithm, best, problem.AssignedCost(best), diagnostics);
        }

        private static int[] Run(AssignmentProblem problem, AlgorithmOptions options, Random random, SolverDiagnostics diagnostics)
        {
            int poolSize = problem.CandidatePool.Length;
            var greedy = problem.CreateGreedySolution();
            double greedyValue = problem.Evaluate(greedy);
            double scale = Math.Max(1.0, greedyValue);

            // Best solution seen by the fitness function. GAF may evaluate in parallel, hence the lock.
            var sync = new object();
            var best = greedy;
            double bestValue = greedyValue;
            int evaluations = 0;

            double Fitness(Chromosome chromosome)
            {
                var order = chromosome.Genes.Select(g => (int)g.RealValue).ToArray();
                var solution = problem.DecodePermutation(order);
                double value = problem.Evaluate(solution);

                lock (sync)
                {
                    evaluations++;
                    if (value < bestValue)
                    {
                        bestValue = value;
                        best = solution;
                    }
                }

                return 1.0 / (1.0 + value / scale);
            }

            var population = new GafPopulation();
            population.Solutions.Add(ToChromosome(problem.EncodeAsPermutation(greedy, random)));
            for (int c = 1; c < Math.Max(2, options.GaPopulationSize); c++)
            {
                var order = Enumerable.Range(0, poolSize).ToArray();
                random.Shuffle(order);
                population.Solutions.Add(ToChromosome(order));
            }

            var ga = new GeneticAlgorithm(population, Fitness);
            ga.Operators.Add(new Elite(options.GaElitismPercentage));
            // allowDuplicates refers to identical chromosomes in the population (genes stay a permutation
            // with ordered crossover). Forbidding them makes GAF throw on small pools, which have few
            // distinct permutations.
            ga.Operators.Add(new Crossover(options.GaCrossoverProbability, true, CrossoverType.DoublePointOrdered));
            ga.Operators.Add(new SwapMutate(options.GaMutationProbability));

            double lastBest = bestValue;
            int generationsWithoutImprovement = 0;
            ga.OnGenerationComplete += (_, _) =>
            {
                double current;
                lock (sync)
                {
                    current = bestValue;
                    diagnostics.AddEvaluations(evaluations);
                    evaluations = 0;
                }

                generationsWithoutImprovement = current < lastBest - 1e-9 ? 0 : generationsWithoutImprovement + 1;
                lastBest = Math.Min(lastBest, current);
                diagnostics.RecordIteration(current);
            };

            ga.Run((_, generation, _) =>
                generation >= options.GaMaxGenerations ||
                generationsWithoutImprovement >= options.MaxIterationsWithoutImprovement ||
                diagnostics.ElapsedMilliseconds > options.TimeBudgetMilliseconds);

            lock (sync)
                return best;
        }

        private static Chromosome ToChromosome(IEnumerable<int> order)
        {
            var chromosome = new Chromosome();
            foreach (var position in order)
                chromosome.Genes.Add(new Gene((double)position));

            return chromosome;
        }
    }
}
