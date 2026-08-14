namespace WMS.SLAP.Algorithm.Domain.AggregateModels.PartyAggregate.Employees
{
    public class Employee : Entity, IAggregateRoot
    {
        [Key]
        public string employeeId { get; set; }

        public string employeeName { get; set; }
        public string employeeClassId { get; set; }

        public List<InventoryReceipt> inventoryReceipts { get; set; }
        public List<InventoryIssue> inventoryIssues { get; set; }

        public Employee(string employeeId, string employeeName, string employeeClassId)
        {
            this.employeeId = employeeId;
            this.employeeName = employeeName;
            this.employeeClassId = employeeClassId;
        }
    }
}
