namespace WMS.SLAP.Algorithm.Domain.InterfaceRepositories.ILocation
{
    public interface ILocationRepository : IRepository<Location>
    {
        Task<List<Location>> GetLocationsByWarehouseId(string warehouseId);
    }
}
