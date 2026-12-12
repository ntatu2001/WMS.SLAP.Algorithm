namespace WMS.SLAP.Algorithm.Algorithm.Core
{
    /// <summary>
    /// Shared pieces of the permutation-encoded solvers (GA and DE).
    /// </summary>
    public static class PermutationSearch
    {
        /// <summary>Pools at or below this size are solved by trying every permutation (at most 5! = 120).</summary>
        public const int ExhaustivePoolSize = 5;

        /// <summary>
        /// Tries every ordering of a tiny candidate pool. Evolutionary operators need a handful of genes
        /// to work with, and for such pools full enumeration is cheaper anyway.
        /// </summary>
        public static int[] SolveExhaustively(AssignmentProblem problem, SolverDiagnostics diagnostics)
        {
            int length = problem.CandidatePool.Length;
            var best = problem.CreateGreedySolution();
            double bestValue = problem.Evaluate(best);

            foreach (var order in Permutations(Enumerable.Range(0, length).ToArray()))
            {
                var candidate = problem.DecodePermutation(order);
                double value = problem.Evaluate(candidate);
                diagnostics.AddEvaluations(1);
                if (value < bestValue)
                {
                    bestValue = value;
                    best = candidate;
                }
            }

            diagnostics.RecordIteration(bestValue);
            return best;
        }

        private static IEnumerable<int[]> Permutations(int[] items)
        {
            if (items.Length <= 1)
            {
                yield return items;
                yield break;
            }

            for (int i = 0; i < items.Length; i++)
            {
                var rest = items.Where((_, index) => index != i).ToArray();
                foreach (var tail in Permutations(rest))
                    yield return new[] { items[i] }.Concat(tail).ToArray();
            }
        }
    }
}
