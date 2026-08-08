namespace WMS.SLAP.Algorithm.Domain.InterfaceRepositories.IInventoryReceipts
{
    public interface IInventoryReceiptRepository : IRepository<InventoryReceipt>
    {
        Task<IEnumerable<InventoryReceipt>> GetAll();
    }
}
