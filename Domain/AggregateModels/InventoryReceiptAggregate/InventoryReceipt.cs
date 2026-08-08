namespace WMS.SLAP.Algorithm.Domain.AggregateModels.InventoryReceiptAggregate
{
    public class InventoryReceipt : Entity, IAggregateRoot
    {
        [Key]
        public string inventoryReceiptId { get; set; }

        public DateTime receiptDate { get; set; }
        public ReceiptStatus receiptStatus { get; set; }

        [ForeignKey("supplierId")]
        public string supplierId { get; set; }
        public Supplier supplier { get; set; }

        [ForeignKey("employeeId")]
        public string employeeId { get; set; }
        public Employee receivedBy { get; set; }

        [ForeignKey("warehouseId")]
        public string warehouseId { get; set; }
        public Warehouse warehouse { get; set; }

        public List<InventoryReceiptEntry> entries { get; set; }

        public InventoryReceipt(string inventoryReceiptId, DateTime receiptDate, ReceiptStatus receiptStatus, string supplierId, string employeeId, string warehouseId)
        {
            this.inventoryReceiptId = inventoryReceiptId;
            this.receiptDate = receiptDate;
            this.receiptStatus = receiptStatus;
            this.supplierId = supplierId;
            this.employeeId = employeeId;
            this.warehouseId = warehouseId;
            this.entries = new List<InventoryReceiptEntry>();
        }
    }
}
