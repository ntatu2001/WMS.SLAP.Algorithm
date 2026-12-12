using WMS.SLAP.Algorithm.Algorithm.Core;

namespace WMS.SLAP.Algorithm.Algorithm.Hungarian
{
    /// <summary>
    /// Exact solver. With one sublot per location and a cost that depends only on the
    /// (sublot, location) pair, the problem is a rectangular linear assignment problem, which the
    /// Hungarian method (Kuhn-Munkres with potentials) solves optimally in O(k^2 x P), where k is the
    /// number of sublots and P the candidate pool size.
    ///
    /// Columns: the P candidate locations, plus one "leave unassigned" column per sublot priced at
    /// <see cref="AssignmentProblem.UnassignedCost"/>. When there is not enough room, the solver
    /// therefore leaves out as few sublots as possible, preferring the slow movers, and minimises the cost of the rest.
    /// </summary>
    public class HungarianSolver : ISlapSolver
    {
        public AlgorithmType Algorithm => AlgorithmType.Optimal;

        public SolverResult Solve(AssignmentProblem problem, AlgorithmOptions options)
        {
            var diagnostics = new SolverDiagnostics();
            int k = problem.SubLotCount;
            var pool = problem.CandidatePool;
            int p = pool.Length;
            int columns = p + k;

            var locationOf = new int[k];
            Array.Fill(locationOf, AssignmentProblem.Unassigned);

            if (k > 0 && p > 0)
            {
                // Any infeasible pair costs more than leaving every sublot unassigned, so it is never chosen.
                double forbidden = problem.UnassignedPenalty * (k + 2);
                double CostAt(int row, int column)
                {
                    if (column >= p)
                        return problem.UnassignedCost(row);

                    int location = pool[column];
                    return problem.IsFeasible(row, location) ? problem.Cost(row, location) : forbidden;
                }

                var rowOfColumn = Solve(k, columns, CostAt);
                for (int column = 0; column < p; column++)
                {
                    int row = rowOfColumn[column];
                    if (row >= 0 && problem.IsFeasible(row, pool[column]))
                        locationOf[row] = pool[column];
                }

                diagnostics.AddEvaluations(k * columns);
            }

            problem.EnsureValid(locationOf);
            var objective = problem.AssignedCost(locationOf);
            diagnostics.RecordIteration(objective);
            diagnostics.Stop();

            return new SolverResult(Algorithm, locationOf, objective, diagnostics);
        }

        /// <summary>
        /// Hungarian method for an n x m cost matrix with n &lt;= m. Returns, for each column,
        /// the row assigned to it or -1.
        /// </summary>
        private static int[] Solve(int n, int m, Func<int, int, double> cost)
        {
            // 1-based arrays as in the classic formulation; index 0 is a sentinel.
            var u = new double[n + 1];
            var v = new double[m + 1];
            var rowOfColumn = new int[m + 1];
            var way = new int[m + 1];
            var minSlack = new double[m + 1];
            var used = new bool[m + 1];

            for (int row = 1; row <= n; row++)
            {
                rowOfColumn[0] = row;
                int column0 = 0;
                Array.Fill(minSlack, double.PositiveInfinity);
                Array.Clear(used);

                do
                {
                    used[column0] = true;
                    int row0 = rowOfColumn[column0];
                    double delta = double.PositiveInfinity;
                    int column1 = 0;

                    for (int column = 1; column <= m; column++)
                    {
                        if (used[column])
                            continue;

                        double slack = cost(row0 - 1, column - 1) - u[row0] - v[column];
                        if (slack < minSlack[column])
                        {
                            minSlack[column] = slack;
                            way[column] = column0;
                        }

                        if (minSlack[column] < delta)
                        {
                            delta = minSlack[column];
                            column1 = column;
                        }
                    }

                    for (int column = 0; column <= m; column++)
                    {
                        if (used[column])
                        {
                            u[rowOfColumn[column]] += delta;
                            v[column] -= delta;
                        }
                        else
                        {
                            minSlack[column] -= delta;
                        }
                    }

                    column0 = column1;
                }
                while (rowOfColumn[column0] != 0);

                do
                {
                    int column1 = way[column0];
                    rowOfColumn[column0] = rowOfColumn[column1];
                    column0 = column1;
                }
                while (column0 != 0);
            }

            var result = new int[m];
            for (int column = 1; column <= m; column++)
                result[column - 1] = rowOfColumn[column] - 1;

            return result;
        }
    }
}
