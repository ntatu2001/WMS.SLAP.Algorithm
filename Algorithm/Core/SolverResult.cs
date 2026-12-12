using System.Diagnostics;

namespace WMS.SLAP.Algorithm.Algorithm.Core
{
    /// <summary>
    /// The outcome of one solver run: the location index (into <see cref="AssignmentProblem.Locations"/>)
    /// chosen for every sublot, or <see cref="AssignmentProblem.Unassigned"/>.
    /// </summary>
    public class SolverResult
    {
        public AlgorithmType Algorithm { get; }
        public int[] LocationOf { get; }

        /// <summary>Total cost of the assigned sublots (sum of movement ratio x distance).</summary>
        public double ObjectiveValue { get; }

        public SolverDiagnostics Diagnostics { get; }

        public SolverResult(AlgorithmType algorithm, int[] locationOf, double objectiveValue, SolverDiagnostics diagnostics)
        {
            Algorithm = algorithm;
            LocationOf = locationOf;
            ObjectiveValue = objectiveValue;
            Diagnostics = diagnostics;
        }
    }

    /// <summary>
    /// Convergence data of a run (kept for comparing the algorithms, e.g. objective value over time).
    /// </summary>
    public class SolverDiagnostics
    {
        private readonly Stopwatch _stopwatch = Stopwatch.StartNew();

        public List<(double Time, double ObjectValue)> TimeChangeObjectValues { get; } = new();
        public List<(int SolutionCount, double ObjectValue)> SolutionChangeObjectValues { get; } = new();
        public int EvaluatedSolutions { get; private set; }
        public int Iterations { get; private set; }
        public long ElapsedMilliseconds => _stopwatch.ElapsedMilliseconds;
        public double ElapsedSeconds => _stopwatch.Elapsed.TotalSeconds;

        public void AddEvaluations(int count) => EvaluatedSolutions += count;

        /// <summary>Records the best objective value at the end of an iteration or generation.</summary>
        public void RecordIteration(double bestObjectValue)
        {
            Iterations++;
            TimeChangeObjectValues.Add((ElapsedSeconds, bestObjectValue));
            SolutionChangeObjectValues.Add((EvaluatedSolutions, bestObjectValue));
        }

        public void Stop() => _stopwatch.Stop();
    }
}
