using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Infrastructure.Persistence.Configurations
{
    public class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariant>
    {
        public void Configure(EntityTypeBuilder<ProductVariant> builder)
        {
            builder.Property(v => v.Sku).IsRequired().HasMaxLength(50);
            builder.Property(v => v.Length).HasMaxLength(50);
            builder.Property(v => v.Colour).HasMaxLength(50);
            builder.Property(v => v.Texture).HasMaxLength(50);
            builder.Property(v => v.Size).HasMaxLength(50);
            builder.Property(v => v.Price).HasColumnType("decimal(10,2)");

            builder.HasIndex(v => new { v.StoreId, v.Sku }).IsUnique();
            builder.HasIndex(v => v.ProductId);

            builder.HasOne(v => v.Product)
                   .WithMany(p => p.Variants)
                   .HasForeignKey(v => v.ProductId)
                   .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
