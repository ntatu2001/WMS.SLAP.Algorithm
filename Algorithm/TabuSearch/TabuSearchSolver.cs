using WMS.SLAP.Algorithm.Algorithm.Core;

namespace WMS.SLAP.Algorithm.Algorithm.TabuSearch
{
    /// <summary>
    /// Tabu Search over sublot -> location assignments.
    ///
    /// Starts from the greedy solution. Each iteration takes the best non-tabu move among:
    ///   - relocate: move one sublot (or place an unassigned one) into a free candidate location;
    ///   - swap: exchange the locations of two sublots, when both stay feasible.
    /// A move's effect on the objective is computed in O(1). After a sublot leaves a location,
    /// moving it back there is tabu for a few iterations; a tabu move is still allowed when it
    /// beats the best solution found so far (aspiration).
    /// </summary>
    public class TabuSearchSolver : ISlapSolver
    {
        private const double Epsilon = 1e-9;

        public AlgorithmType Algorithm => AlgorithmType.TabuSearch;

        public SolverResult Solve(AssignmentProblem problem, AlgorithmOptions options)
        {
            var diagnostics = new SolverDiagnostics();
            var random = options.CreateRandom();
            int k = problem.SubLotCount;
            int n = problem.LocationCount;

            var current = problem.CreateGreedySolution();
            var owner = new int[n];
            Array.Fill(owner, AssignmentProblem.Unassigned);
            for (int i = 0; i < k; i++)
                if (current[i] != AssignmentProblem.Unassigned)
                    owner[current[i]] = i;

            double currentValue = problem.Evaluate(current);
            double bestValue = currentValue;
            var best = (int[])current.Clone();
            diagnostics.AddEvaluations(1);
            diagnostics.RecordIteration(bestValue);

            int baseTenure = Math.Max(5, (int)Math.Sqrt(problem.CandidatePool.Length));
            var tabuUntil = new Dictionary<long, int>();
            bool IsTabu(int subLot, int location, int iteration) =>
                tabuUntil.TryGetValue((long)subLot * n + location, out int until) && until > iteration;
            void MakeTabu(int subLot, int location, int iteration) =>
                tabuUntil[(long)subLot * n + location] = iteration + baseTenure + random.Next(baseTenure / 2 + 1);

            double CostOf(int subLot, int location) =>
                location == AssignmentProblem.Unassigned ? problem.UnassignedCost(subLot) : problem.Cost(subLot, location);

            int iterationsWithoutImprovement = 0;
            for (int iteration = 0; iteration < options.TabuMaxIterations && k > 0; iteration++)
            {
                if (diagnostics.ElapsedMilliseconds > options.TimeBudgetMilliseconds ||
                    iterationsWithoutImprovement >= options.MaxIterationsWithoutImprovement)
                    break;

                // Best admissible move of this iteration: (subLot, target) for relocate, (subLot, other) for swap.
                double bestDelta = double.PositiveInfinity;
                int moveSubLot = -1, moveTarget = -1, swapWith = -1;
                int evaluated = 0;

                for (int i = 0; i < k; i++)
                {
                    double leaving = CostOf(i, current[i]);
                    foreach (var j in problem.Candidates[i])
                    {
                        if (owner[j] != AssignmentProblem.Unassigned)
                            continue;

                        evaluated++;
                        double delta = problem.Cost(i, j) - leaving;
                        bool admissible = !IsTabu(i, j, iteration) || currentValue + delta < bestValue - Epsilon;
                        if (admissible && delta < bestDelta)
                        {
                            bestDelta = delta;
                            moveSubLot = i;
                            moveTarget = j;
                            swapWith = -1;
                        }
                    }
                }

                for (int i = 0; i < k; i++)
                {
                    int a = current[i];
                    if (a == AssignmentProblem.Unassigned)
                        continue;

                    for (int other = i + 1; other < k; other++)
                    {
                        int b = current[other];
                        // Equal movement ratios make a swap cost-neutral, so skip those.
                        if (b == AssignmentProblem.Unassigned || problem.MovementRatio[i] == problem.MovementRatio[other])
                            continue;
                        if (!problem.IsFeasible(i, b) || !problem.IsFeasible(other, a))
                            continue;

                        evaluated++;
                        double delta = problem.Cost(i, b) + problem.Cost(other, a) - problem.Cost(i, a) - problem.Cost(other, b);
                        bool tabu = IsTabu(i, b, iteration) || IsTabu(other, a, iteration);
                        bool admissible = !tabu || currentValue + delta < bestValue - Epsilon;
                        if (admissible && delta < bestDelta)
                        {
                            bestDelta = delta;
                            moveSubLot = i;
                            moveTarget = b;
                            swapWith = other;
                        }
                    }
                }

                diagnostics.AddEvaluations(evaluated);
                if (moveSubLot < 0)
                    break; // every move is tabu and none improves on the best: nothing left to explore

                if (swapWith < 0)
                {
                    int from = current[moveSubLot];
                    if (from != AssignmentProblem.Unassigned)
                    {
                        owner[from] = AssignmentProblem.Unassigned;
                        MakeTabu(moveSubLot, from, iteration);
                    }

                    current[moveSubLot] = moveTarget;
                    owner[moveTarget] = moveSubLot;
                }
                else
                {
                    int a = current[moveSubLot];
                    int b = current[swapWith];
                    current[moveSubLot] = b;
                    current[swapWith] = a;
                    owner[a] = swapWith;
                    owner[b] = moveSubLot;
                    MakeTabu(moveSubLot, a, iteration);
                    MakeTabu(swapWith, b, iteration);
                }

                currentValue += bestDelta;
                if (currentValue < bestValue - Epsilon)
                {
                    // Re-evaluate exactly so floating-point drift from the deltas does not accumulate.
                    currentValue = problem.Evaluate(current);
                    bestValue = currentValue;
                    Array.Copy(current, best, k);
                    iterationsWithoutImprovement = 0;
                }
                else
                {
                    iterationsWithoutImprovement++;
                }

                diagnostics.RecordIteration(bestValue);
            }

            problem.EnsureValid(best);
            diagnostics.Stop();
            return new SolverResult(Algorithm, best, problem.AssignedCost(best), diagnostics);
        }
    }
}
