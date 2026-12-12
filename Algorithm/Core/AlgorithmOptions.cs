namespace WMS.SLAP.Algorithm.Algorithm.Core
{
    /// <summary>
    /// Tuning parameters for the SLAP solvers. Bound from the "SlapAlgorithm" section of appsettings.json.
    /// Every metaheuristic stops at whichever limit it reaches first: its iteration/generation cap,
    /// the number of iterations without improvement, or the time budget.
    /// </summary>
    public class AlgorithmOptions
    {
        public const string SectionName = "SlapAlgorithm";

        /// <summary>Wall-clock budget for one solver run, in milliseconds.</summary>
        public int TimeBudgetMilliseconds { get; set; } = 2000;

        /// <summary>Stop when the best objective has not improved for this many iterations/generations.</summary>
        public int MaxIterationsWithoutImprovement { get; set; } = 100;

        /// <summary>Seed for the random generator; null gives a different run every time.</summary>
        public int? Seed { get; set; }

        /// <summary>
        /// Lower bound of nearest feasible locations kept per sublot. The effective value is
        /// max(this, 3 x number of sublots), which keeps the optimal solution reachable.
        /// </summary>
        public int MinCandidatesPerSubLot { get; set; } = 50;

        // Tabu Search
        public int TabuMaxIterations { get; set; } = 500;

        // Genetic Algorithm
        public int GaPopulationSize { get; set; } = 50;
        public int GaMaxGenerations { get; set; } = 300;
        public double GaCrossoverProbability { get; set; } = 0.9;
        public double GaMutationProbability { get; set; } = 0.1;
        public int GaElitismPercentage { get; set; } = 10;

        // Differential Evolution
        public int DePopulationSize { get; set; } = 30;
        public int DeMaxGenerations { get; set; } = 300;
        public double DeDifferentialWeight { get; set; } = 0.5;
        public double DeCrossoverProbability { get; set; } = 0.9;

        public Random CreateRandom() => Seed.HasValue ? new Random(Seed.Value) : new Random();
    }
}
