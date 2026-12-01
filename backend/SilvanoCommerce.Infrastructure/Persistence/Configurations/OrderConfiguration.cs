using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SilvanoCommerce.Application.Orders;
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
            builder.Property(o => o.PaymentCheckoutId).HasMaxLength(100);
            // Gateways that confirm by their own checkout id (Yoco) are matched to the order through this.
            builder.HasIndex(o => o.PaymentCheckoutId);

            builder.Property(o => o.FulfilmentMethod).HasConversion<string>().HasMaxLength(20);
            builder.Property(o => o.FulfilmentNote).HasMaxLength(FulfilmentRules.MaxNoteLength);
            builder.Property(o => o.FulfilmentStatus).HasConversion<string>().HasMaxLength(30);
            builder.Property(o => o.TrackingNumber).HasMaxLength(FulfilmentStatusRules.MaxTrackingNumberLength);
            builder.Property(o => o.TrackingUrl).HasMaxLength(FulfilmentStatusRules.MaxTrackingUrlLength);
            builder.Property(o => o.Phone).HasMaxLength(PhoneNumbers.MaxLength);
            builder.Property(o => o.Channel).HasConversion<string>().HasMaxLength(20);
            // Columns on Orders (DeliveryAddress_Line1, ...), all empty for collection orders.
            builder.OwnsOne(o => o.DeliveryAddress, address =>
            {
                address.Property(a => a.Line1).HasMaxLength(FulfilmentRules.MaxLineLength);
                address.Property(a => a.Line2).HasMaxLength(FulfilmentRules.MaxLineLength);
                address.Property(a => a.Suburb).HasMaxLength(FulfilmentRules.MaxPlaceLength);
                address.Property(a => a.City).HasMaxLength(FulfilmentRules.MaxPlaceLength);
                address.Property(a => a.Province).HasMaxLength(30);
                address.Property(a => a.PostalCode).HasMaxLength(4);
            });

            builder.HasOne(o => o.Customer)
                   .WithMany(c => c.Orders)
                   .HasForeignKey(o => o.CustomerId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(o => o.CustomerId);
        }
    }
}
