namespace WMS.SLAP.Algorithm.Infrastructure.EFConfigurations.PartyConfigurations
{
    public class EmployeeEntityTypeConfiguration : IEntityTypeConfiguration<Employee>
    {
        public void Configure(EntityTypeBuilder<Employee> builder)
        {
            builder.HasKey(b => b.employeeId);

            builder.Property(b => b.employeeName)
                .IsRequired();

            builder.Property(b => b.employeeClassId)
                .IsRequired();
        }
    }
}
