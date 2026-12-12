namespace WMS.SLAP.Algorithm.Domain.Enum
{
    public enum AlgorithmType
    {
        TabuSearch,
        GeneticAlgorithm,
        DifferentialEvolution,

        /// <summary>Exact solution of the assignment problem (Hungarian method).</summary>
        Optimal,
    }
}
