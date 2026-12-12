namespace WMS.SLAP.Algorithm.Application.Queries
{
    public static class LayoutLocations
    {
        /// <summary>
        /// Locations shown in a layout view. Mirrors LocationRepository.GetLocationsByWarehouseId:
        /// warehouse TP01 hides its placeholder "Empty" location.
        /// </summary>
        public static IEnumerable<Location> Select(string warehouseId, IEnumerable<Location> locations)
        {
            return warehouseId.Equals("TP01", StringComparison.OrdinalIgnoreCase)
                ? locations.Where(x => x.locationId != "Empty")
                : locations;
        }
    }
}
