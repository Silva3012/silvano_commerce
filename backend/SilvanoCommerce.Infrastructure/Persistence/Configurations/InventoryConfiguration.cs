using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Infrastructure.Persistence.Configurations
{
    public class InventoryConfiguration : IEntityTypeConfiguration<Inventory>
    {
        public void Configure(EntityTypeBuilder<Inventory> builder)
        {
            builder.HasIndex(i => i.ProductVariantId).IsUnique();

            // Npgsql maps a uint row version to Postgres's xmin system column: no column of our own to maintain.
            builder.Property(i => i.Version).IsRowVersion();

            // The last line of defence: whatever the code does, stock never goes below zero.
            builder.ToTable(t => t.HasCheckConstraint("CK_Inventories_Quantity_NotNegative", "\"Quantity\" >= 0"));

            builder.HasOne(i => i.ProductVariant)
                   .WithOne(v => v.Inventory)
                   .HasForeignKey<Inventory>(i => i.ProductVariantId)
                   .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
