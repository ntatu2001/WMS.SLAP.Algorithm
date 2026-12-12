using WMS.SLAP.Algorithm.Algorithm.DifferentialEvolutions;
using WMS.SLAP.Algorithm.Algorithm.GeneticAlgorithms;
using WMS.SLAP.Algorithm.Algorithm.Hungarian;
using WMS.SLAP.Algorithm.Algorithm.TabuSearch;

namespace WMS.SLAP.Algorithm.Algorithm.Core
{
    /// <summary>
    /// A method that assigns the sublots of an <see cref="AssignmentProblem"/> to locations.
    /// Implementations keep all state local to one Solve call, so concurrent requests cannot interfere.
    /// </summary>
    public interface ISlapSolver
    {
        AlgorithmType Algorithm { get; }

        SolverResult Solve(AssignmentProblem problem, AlgorithmOptions options);
    }

    public static class SlapSolverFactory
    {
        public static ISlapSolver Create(AlgorithmType algorithm) => algorithm switch
        {
            AlgorithmType.TabuSearch => new TabuSearchSolver(),
            AlgorithmType.GeneticAlgorithm => new GeneticSolver(),
            AlgorithmType.DifferentialEvolution => new DifferentialEvolutionSolver(),
            AlgorithmType.Optimal => new HungarianSolver(),
            _ => throw new ArgumentOutOfRangeException(nameof(algorithm), algorithm, "Unsupported algorithm type.")
        };
    }
}
