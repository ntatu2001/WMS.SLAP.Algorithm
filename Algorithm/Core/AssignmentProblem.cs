namespace WMS.SLAP.Algorithm.Algorithm.Core
{
    /// <summary>
    /// The storage location assignment problem for one scheduling run, with every value the solvers
    /// need computed once up front.
    ///
    /// Each sublot gets at most one location and each location receives at most one sublot.
    /// Assigning sublot i to location j costs movementRatio[i] x distanceToIOPoint[j], and is only
    /// allowed when it is feasible: the location level is within the material's StorageLevel limit
    /// and the sublot volume fits in the location's free volume. Both are hard constraints, so no
    /// solver can return an overfilled location or a level the material does not allow.
    /// </summary>
    public class AssignmentProblem
    {
        public const int Unassigned = -1;
        private const double VolumeTolerance = 1e-9;

        public IReadOnlyList<ReceiptSublot> SubLots { get; }
        public IReadOnlyList<Location> Locations { get; }
        public int SubLotCount => SubLots.Count;
        public int LocationCount => Locations.Count;

        // Per location
        public double[] Distance { get; }
        public int[] Level { get; }
        public double[] Volume { get; }
        public double[] FreeVolume { get; }

        /// <summary>False for locations that cannot receive anything (unparseable id, no volume, unknown stock).</summary>
        public bool[] IsUsable { get; }

        // Per sublot
        public double[] MovementRatio { get; }
        public int[] LimitLevel { get; }
        public double[] SubLotVolume { get; }

        /// <summary>For each sublot, the nearest feasible locations (indices into Locations), sorted by distance.</summary>
        public int[][] Candidates { get; }

        /// <summary>For each sublot, how many locations are feasible in total (before truncation).</summary>
        public int[] FeasibleLocationCount { get; }

        /// <summary>Distinct locations that appear in at least one candidate list, sorted by distance.</summary>
        public int[] CandidatePool { get; }

        /// <summary>
        /// Largest cost charged for leaving a sublot unassigned (see <see cref="UnassignedCost"/>).
        /// </summary>
        public double UnassignedPenalty { get; }

        private readonly double _unassignedBase;
        private readonly double _unassignedPerRatio;

        /// <summary>
        /// Cost charged for leaving sublot <paramref name="subLot"/> unassigned: a base larger than any
        /// difference in assignment cost, so solvers first assign as many sublots as possible, plus a
        /// term proportional to the movement ratio, so that when room runs out the slow movers are the
        /// ones left out (not the fast movers, which a flat penalty would drop first because they cost most).
        /// </summary>
        public double UnassignedCost(int subLot) => _unassignedBase + Math.Max(0, MovementRatio[subLot]) * _unassignedPerRatio;

        private AssignmentProblem(IReadOnlyList<ReceiptSublot> subLots, IReadOnlyList<Location> locations, int minCandidatesPerSubLot)
        {
            SubLots = subLots;
            Locations = locations;

            int n = locations.Count;
            Distance = new double[n];
            Level = new int[n];
            Volume = new double[n];
            FreeVolume = new double[n];
            IsUsable = new bool[n];

            for (int j = 0; j < n; j++)
            {
                var location = locations[j];
                bool hasIdentity = location.TryGetLocationIdentification(out _, out _, out _, out _, out _);
                Level[j] = location.GetStorageLevel();
                Distance[j] = hasIdentity ? location.GetDistanceToIOPoint() : 0;
                Volume[j] = location.GetLocationVolume();

                var usedVolume = GetStoredVolume(location);
                FreeVolume[j] = double.IsFinite(usedVolume) ? Math.Max(0, Volume[j] - usedVolume) : 0;
                IsUsable[j] = hasIdentity && Volume[j] > 0 && FreeVolume[j] > VolumeTolerance;
            }

            int k = subLots.Count;
            MovementRatio = new double[k];
            LimitLevel = new int[k];
            SubLotVolume = new double[k];

            for (int i = 0; i < k; i++)
            {
                var material = subLots[i].GetMaterial();
                MovementRatio[i] = material?.GetMovementRatio() ?? 0;
                LimitLevel[i] = material?.GetLimitStorageLevel() ?? 0;
                SubLotVolume[i] = subLots[i].GetSubLotVolume();
            }

            // Nearest-first order of the usable locations, shared by every candidate list.
            var byDistance = Enumerable.Range(0, n)
                                       .Where(j => IsUsable[j])
                                       .OrderBy(j => Distance[j])
                                       .ThenBy(j => j)
                                       .ToArray();

            // Keeping max(minCandidates, 3k) nearest candidates per sublot loses nothing: a sublot whose
            // list was cut has at least k options, so it can always take a free one at least as close
            // as anything it was given outside the list.
            int keep = Math.Max(minCandidatesPerSubLot, 3 * k);
            Candidates = new int[k][];
            FeasibleLocationCount = new int[k];
            var pool = new HashSet<int>();

            for (int i = 0; i < k; i++)
            {
                var list = new List<int>(Math.Min(keep, byDistance.Length));
                int feasible = 0;
                foreach (var j in byDistance)
                {
                    if (!IsFeasible(i, j))
                        continue;

                    feasible++;
                    if (list.Count < keep)
                        list.Add(j);
                }

                Candidates[i] = list.ToArray();
                FeasibleLocationCount[i] = feasible;
                pool.UnionWith(list);
            }

            CandidatePool = pool.OrderBy(j => Distance[j]).ThenBy(j => j).ToArray();

            double maxDistance = CandidatePool.Length > 0 ? CandidatePool.Max(j => Distance[j]) : 0;
            double totalRatio = MovementRatio.Sum(r => Math.Max(0, r));
            double maxRatio = MovementRatio.Length > 0 ? MovementRatio.Max(r => Math.Max(0, r)) : 0;
            _unassignedPerRatio = maxDistance + 1.0;
            // Exceeds any change in assignment cost (<= totalRatio x maxDistance) plus any change in the
            // ratio terms (<= totalRatio x (maxDistance + 1)), so one more assigned sublot always wins.
            _unassignedBase = totalRatio * (2 * maxDistance + 1.0) + 1.0;
            UnassignedPenalty = _unassignedBase + maxRatio * _unassignedPerRatio;
        }

        /// <summary>
        /// Builds the problem. The sublots must already be ordered by priority (highest movement ratio first),
        /// which is the order greedy construction and the permutation decoders follow.
        /// </summary>
        public static AssignmentProblem Create(IReadOnlyList<ReceiptSublot> subLots, IReadOnlyList<Location> locations, int minCandidatesPerSubLot = 50)
        {
            ArgumentNullException.ThrowIfNull(subLots);
            ArgumentNullException.ThrowIfNull(locations);
            return new AssignmentProblem(subLots, locations, minCandidatesPerSubLot);
        }

        /// <summary>
        /// Volume already taken in a location by existing stock. Returns +infinity when the stock volume
        /// cannot be determined (missing material or packet data), so that location is treated as full
        /// instead of being wrongly treated as empty.
        /// </summary>
        private static double GetStoredVolume(Location location)
        {
            double used = 0;
            if (location.materialSubLots is null)
                return used;

            foreach (var subLot in location.materialSubLots)
            {
                if (subLot.existingQuantity <= 0)
                    continue;

                var material = subLot.GetMaterial();
                if (material is null || material.GetPacketSize() <= 0 || material.GetPacketVolume() <= 0)
                    return double.PositiveInfinity;

                used += subLot.GetSublotVolume();
            }

            return used;
        }

        public bool IsFeasible(int subLot, int location)
        {
            return IsUsable[location]
                && Level[location] <= LimitLevel[subLot]
                && SubLotVolume[subLot] <= FreeVolume[location] + VolumeTolerance;
        }

        public double Cost(int subLot, int location) => MovementRatio[subLot] * Distance[location];

        /// <summary>Objective of a complete solution: assignment cost plus the penalty for unassigned sublots.</summary>
        public double Evaluate(int[] locationOf)
        {
            double total = 0;
            for (int i = 0; i < locationOf.Length; i++)
                total += locationOf[i] == Unassigned ? UnassignedCost(i) : Cost(i, locationOf[i]);

            return total;
        }

        /// <summary>Assignment cost only (no penalty), i.e. the value reported to the user.</summary>
        public double AssignedCost(int[] locationOf)
        {
            double total = 0;
            for (int i = 0; i < locationOf.Length; i++)
                if (locationOf[i] != Unassigned)
                    total += Cost(i, locationOf[i]);

            return total;
        }

        /// <summary>
        /// Throws when a solution breaks a constraint: wrong length, a location used twice,
        /// or an infeasible pair. Guards against solver bugs before results leave the algorithm.
        /// </summary>
        public void EnsureValid(int[] locationOf)
        {
            if (locationOf.Length != SubLotCount)
                throw new InvalidOperationException($"Solution has {locationOf.Length} entries for {SubLotCount} sublots.");

            var used = new HashSet<int>();
            for (int i = 0; i < locationOf.Length; i++)
            {
                int j = locationOf[i];
                if (j == Unassigned)
                    continue;

                if (j < 0 || j >= LocationCount)
                    throw new InvalidOperationException($"Sublot {SubLots[i].receiptSublotId} has location index {j} out of range.");
                if (!used.Add(j))
                    throw new InvalidOperationException($"Location {Locations[j].locationId} is assigned to more than one sublot.");
                if (!IsFeasible(i, j))
                    throw new InvalidOperationException($"Sublot {SubLots[i].receiptSublotId} cannot be stored in {Locations[j].locationId}.");
            }
        }

        /// <summary>
        /// Greedy construction: sublots in priority order each take their nearest free feasible location.
        /// Used as the starting point of Tabu Search and to seed GA/DE.
        /// </summary>
        public int[] CreateGreedySolution()
        {
            var locationOf = new int[SubLotCount];
            var taken = new bool[LocationCount];

            for (int i = 0; i < SubLotCount; i++)
            {
                locationOf[i] = Unassigned;
                foreach (var j in Candidates[i])
                {
                    if (!taken[j])
                    {
                        taken[j] = true;
                        locationOf[i] = j;
                        break;
                    }
                }
            }

            return locationOf;
        }

        /// <summary>
        /// Decodes a permutation of positions in <see cref="CandidatePool"/> into a solution: the sublot of
        /// priority rank r scans the permutation starting at position r (wrapping around) and takes the
        /// first free location it is allowed to use. Every permutation decodes to a valid solution.
        /// </summary>
        public int[] DecodePermutation(IReadOnlyList<int> poolOrder, bool[]? takenBuffer = null)
        {
            var locationOf = new int[SubLotCount];
            var taken = takenBuffer ?? new bool[LocationCount];
            int length = poolOrder.Count;

            for (int i = 0; i < SubLotCount; i++)
            {
                locationOf[i] = Unassigned;
                if (length == 0)
                    continue;

                int start = i % length;
                for (int step = 0; step < length; step++)
                {
                    int j = CandidatePool[poolOrder[(start + step) % length]];
                    if (!taken[j] && IsFeasible(i, j))
                    {
                        taken[j] = true;
                        locationOf[i] = j;
                        break;
                    }
                }
            }

            // Leave a caller-supplied buffer clean for reuse.
            if (takenBuffer is not null)
                foreach (var j in locationOf)
                    if (j != Unassigned)
                        takenBuffer[j] = false;

            return locationOf;
        }

        /// <summary>
        /// Builds a pool permutation that decodes back to the given solution: the location of the
        /// sublot of rank r is placed at position r, the remaining pool positions follow in random order.
        /// </summary>
        public int[] EncodeAsPermutation(int[] locationOf, Random random)
        {
            int length = CandidatePool.Length;
            var poolIndexOf = new Dictionary<int, int>(length);
            for (int p = 0; p < length; p++)
                poolIndexOf[CandidatePool[p]] = p;

            var order = new int[length];
            Array.Fill(order, -1);
            var placed = new bool[length];

            for (int i = 0; i < locationOf.Length && i < length; i++)
            {
                if (locationOf[i] != Unassigned && poolIndexOf.TryGetValue(locationOf[i], out int p))
                {
                    order[i] = p;
                    placed[p] = true;
                }
            }

            var rest = Enumerable.Range(0, length).Where(p => !placed[p]).OrderBy(_ => random.Next()).ToArray();
            int next = 0;
            for (int position = 0; position < length; position++)
                if (order[position] == -1)
                    order[position] = rest[next++];

            return order;
        }

        /// <summary>Explains, in Vietnamese for the end user, why a sublot could not be given a location.</summary>
        public string DescribeUnassigned(int subLot)
        {
            int limit = LimitLevel[subLot];
            if (FeasibleLocationCount[subLot] > 0)
                return "Không đủ vị trí trống phù hợp: các vị trí hợp lệ đã được phân bổ cho những sublot có mức độ luân chuyển cao hơn.";

            bool anyLevelOk = Enumerable.Range(0, LocationCount).Any(j => IsUsable[j] && Level[j] <= limit);
            if (!anyLevelOk)
                return $"Không có vị trí còn trống nào ở tầng ≤ {limit} (giới hạn StorageLevel của material).";

            return $"Không có vị trí nào ở tầng ≤ {limit} còn đủ thể tích trống ({SubLotVolume[subLot]:0.###} m³) cho sublot này.";
        }
    }
}
