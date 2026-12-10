namespace WMS.SLAP.Algorithm.Infrastructure.EFConfigurations.MaterialConfigurations.MaterialLots
{
    public class MaterialLotPropertyEntityTypeConfiguration : IEntityTypeConfiguration<MaterialLotProperty>
    {
        public void Configure(EntityTypeBuilder<MaterialLotProperty> builder)
        {
            builder.HasKey(b => b.propertyId);
            builder.Property(b => b.lotNumber)
                .HasColumnName("MaterialLotId");

            builder.Property(b => b.propertyName)
                .IsRequired()
                .HasMaxLength(50);

            builder.Property(b => b.propertyValue)
                .IsRequired()
                .HasMaxLength(50);

            // Unlike the other property tables, this column is an integer in the database
            builder.Property(b => b.unitOfMeasure)
                .HasConversion<int>()
                .IsRequired();

            builder.HasOne(s => s.materialLot)
                .WithMany(s => s.properties)
                .HasForeignKey(s => s.lotNumber)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);
        }
    }

}
