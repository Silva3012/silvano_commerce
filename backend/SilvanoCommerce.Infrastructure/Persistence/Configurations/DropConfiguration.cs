using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Infrastructure.Persistence.Configurations
{
    public class DropConfiguration : IEntityTypeConfiguration<Drop>
    {
        public void Configure(EntityTypeBuilder<Drop> builder)
        {
            builder.Property(d => d.Name).IsRequired().HasMaxLength(200);
            builder.Property(d => d.Description).HasMaxLength(2000);
            builder.Property(d => d.Location).HasMaxLength(200);

            // Deleting a drop leaves its products (and their orders) in place, just no longer grouped.
            builder.HasMany(d => d.Products)
                   .WithOne(p => p.Drop)
                   .HasForeignKey(p => p.DropId)
                   .OnDelete(DeleteBehavior.SetNull);

            builder.HasIndex(d => new { d.StoreId, d.StartsAt });
        }
    }
}
