using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Infrastructure.Persistence.Configurations
{
    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
            builder.Property(o => o.TotalAmount).HasColumnType("decimal(10,2)");
            builder.Property(o => o.PaymentStatus).HasConversion<string>().HasMaxLength(20);
            builder.Property(o => o.PaymentProvider).HasMaxLength(30);
            builder.Property(o => o.PaymentReference).HasMaxLength(100);

            builder.HasOne(o => o.Customer)
                   .WithMany(c => c.Orders)
                   .HasForeignKey(o => o.CustomerId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(o => o.CustomerId);
        }
    }
}
