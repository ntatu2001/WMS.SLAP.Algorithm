namespace WMS.SLAP.Algorithm.Tests.Support
{
    /// <summary>
    /// Synthetic warehouses for benchmarks: a grid of 1.2 m3 locations, about 30% of them partly
    /// filled with existing stock, and receipt lots sized so each lot splits into a known number
    /// of full-location sublots (material packets: 10 units, 0.1 m3 -> 12 packets / 120 units per location).
    /// </summary>
    public static class BenchmarkScenarios
    {
        public const double UnitsPerLocation = 120;

        public static TestWarehouseBuilder Build(int racks, int columns, int levels, int subLotCount, int lotCount = 3, int seed = 42)
        {
            var builder = new TestWarehouseBuilder().WithLocations(racks, columns, levels);
            var random = new Random(seed);

            var materials = new[]
            {
                builder.AddMaterial("M-FAST", storageLevel: levels, tp: 120),
                builder.AddMaterial("M-MID", storageLevel: levels, tp: 40),
                builder.AddMaterial("M-SLOW", storageLevel: Math.Max(1, levels - 2), tp: 5),
            };

            // Existing stock: ~30% of the locations are between 10% and 90% full.
            var stockLot = builder.AddMaterialLot("STOCK-1", materials[1]);
            foreach (var location in builder.Warehouse.locations)
            {
                if (random.NextDouble() < 0.3)
                {
                    var fill = 0.1 + random.NextDouble() * 0.8;
                    builder.AddStock(stockLot, location, Math.Round(UnitsPerLocation * fill / 10) * 10);
                }
            }

            // Spread the requested number of sublots over lotCount receipt lots.
            lotCount = Math.Max(1, Math.Min(lotCount, subLotCount));
            for (int i = 0; i < lotCount; i++)
            {
                int subLots = subLotCount / lotCount + (i < subLotCount % lotCount ? 1 : 0);
                builder.AddReceiptLot($"RL-{i + 1}", materials[i % materials.Length], subLots * UnitsPerLocation);
            }

            return builder;
        }
    }
}
