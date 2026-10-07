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

            builder.HasOne(i => i.ProductVariant)
                   .WithOne(v => v.Inventory)
                   .HasForeignKey<Inventory>(i => i.ProductVariantId)
                   .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
