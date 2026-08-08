namespace WMS.SLAP.Algorithm.Domain.InterfaceRepositories.IInventoryReceipts
{
    public interface IReceiptLotRepository : IRepository<ReceiptLot>
    {
        Task<List<ReceiptLot>> GetAllAsync();
    }
}
