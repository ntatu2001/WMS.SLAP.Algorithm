using WMS.SLAP.Algorithm.Algorithm.Core;

namespace WMS.SLAP.Algorithm.Algorithm.DifferentialEvolutions
{
    /// <summary>
    /// Differential Evolution (DE/rand/1/bin) with random-key encoding.
    ///
    /// An individual is a vector of real keys in [0, 1), one per candidate pool location. Sorting the
    /// keys gives a permutation of the pool, which decodes to an assignment with
    /// <see cref="AssignmentProblem.DecodePermutation"/>. Mutation and crossover act on the real
    /// vector as in classic DE, and any vector decodes to a valid solution, so no repair is needed
    /// (no duplicate or out-of-range location indices).
    /// </summary>
    public class DifferentialEvolutionSolver : ISlapSolver
    {
        public AlgorithmType Algorithm => AlgorithmType.DifferentialEvolution;

        public SolverResult Solve(AssignmentProblem problem, AlgorithmOptions options)
        {
            var diagnostics = new SolverDiagnostics();
            var random = options.CreateRandom();

            int[] best = problem.SubLotCount == 0 || problem.CandidatePool.Length <= PermutationSearch.ExhaustivePoolSize
                ? PermutationSearch.SolveExhaustively(problem, diagnostics)
                : Run(problem, options, random, diagnostics);

            problem.EnsureValid(best);
            diagnostics.Stop();
            return new SolverResult(Algorithm, best, problem.AssignedCost(best), diagnostics);
        }

        private static int[] Run(AssignmentProblem problem, AlgorithmOptions options, Random random, SolverDiagnostics diagnostics)
        {
            int dimensions = problem.CandidatePool.Length;
            int populationSize = Math.Max(4, options.DePopulationSize);
            double f = options.DeDifferentialWeight;
            double cr = options.DeCrossoverProbability;

            var keys = new double[populationSize][];
            var values = new double[populationSize];
            var solutions = new int[populationSize][];
            var takenBuffer = new bool[problem.LocationCount];
            var order = new int[dimensions];

            int[] Decode(double[] key)
            {
                for (int p = 0; p < dimensions; p++)
                    order[p] = p;
                Array.Sort((double[])key.Clone(), order);
                return problem.DecodePermutation(order, takenBuffer);
            }

            // Individual 0 encodes the greedy solution; the rest are random.
            var greedyOrder = problem.EncodeAsPermutation(problem.CreateGreedySolution(), random);
            for (int s = 0; s < populationSize; s++)
            {
                var key = new double[dimensions];
                if (s == 0)
                {
                    for (int position = 0; position < dimensions; position++)
                        key[greedyOrder[position]] = (position + 0.5) / dimensions;
                }
                else
                {
                    for (int d = 0; d < dimensions; d++)
                        key[d] = random.NextDouble();
                }

                keys[s] = key;
                solutions[s] = Decode(key);
                values[s] = problem.Evaluate(solutions[s]);
            }

            diagnostics.AddEvaluations(populationSize);
            int bestIndex = ArgMin(values);
            diagnostics.RecordIteration(values[bestIndex]);

            var trial = new double[dimensions];
            int generationsWithoutImprovement = 0;

            for (int generation = 0; generation < options.DeMaxGenerations; generation++)
            {
                if (generationsWithoutImprovement >= options.MaxIterationsWithoutImprovement ||
                    diagnostics.ElapsedMilliseconds > options.TimeBudgetMilliseconds)
                    break;

                double bestBefore = values[bestIndex];

                for (int target = 0; target < populationSize; target++)
                {
                    PickDistinct(random, populationSize, target, out int a, out int b, out int c);
                    int forced = random.Next(dimensions);

                    for (int d = 0; d < dimensions; d++)
                    {
                        if (d == forced || random.NextDouble() < cr)
                        {
                            double mutant = keys[a][d] + f * (keys[b][d] - keys[c][d]);
                            trial[d] = mutant - Math.Floor(mutant); // wrap back into [0, 1)
                        }
                        else
                        {
                            trial[d] = keys[target][d];
                        }
                    }

                    var trialSolution = Decode(trial);
                    double trialValue = problem.Evaluate(trialSolution);
                    if (trialValue <= values[target])
                    {
                        Array.Copy(trial, keys[target], dimensions);
                        solutions[target] = trialSolution;
                        values[target] = trialValue;
                        if (trialValue < values[bestIndex])
                            bestIndex = target;
                    }
                }

                diagnostics.AddEvaluations(populationSize);
                generationsWithoutImprovement = values[bestIndex] < bestBefore - 1e-9 ? 0 : generationsWithoutImprovement + 1;
                diagnostics.RecordIteration(values[bestIndex]);
            }

            return solutions[bestIndex];
        }

        private static int ArgMin(double[] values)
        {
            int index = 0;
            for (int i = 1; i < values.Length; i++)
                if (values[i] < values[index])
                    index = i;

            return index;
        }

        private static void PickDistinct(Random random, int size, int exclude, out int a, out int b, out int c)
        {
            do { a = random.Next(size); } while (a == exclude);
            do { b = random.Next(size); } while (b == exclude || b == a);
            do { c = random.Next(size); } while (c == exclude || c == a || c == b);
        }
    }
}
