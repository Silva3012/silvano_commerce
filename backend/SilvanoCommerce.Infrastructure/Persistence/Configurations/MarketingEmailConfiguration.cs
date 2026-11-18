using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SilvanoCommerce.Application.Marketing;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Infrastructure.Persistence.Configurations
{
    public class MarketingEmailConfiguration : IEntityTypeConfiguration<MarketingEmail>
    {
        public void Configure(EntityTypeBuilder<MarketingEmail> builder)
        {
            builder.Property(e => e.Subject).IsRequired().HasMaxLength(MarketingEmailService.MaxSubjectLength);
            builder.Property(e => e.Body).IsRequired().HasMaxLength(MarketingEmailService.MaxBodyLength);
            builder.Property(e => e.Audience).HasConversion<string>().HasMaxLength(30);
            builder.Property(e => e.DropName).HasMaxLength(200);

            // Deleting a drop keeps the emails sent to its buyers; they keep the drop's name.
            builder.HasOne<Drop>().WithMany().HasForeignKey(e => e.DropId).OnDelete(DeleteBehavior.SetNull);

            builder.HasMany(e => e.Recipients)
                   .WithOne(r => r.MarketingEmail)
                   .HasForeignKey(r => r.MarketingEmailId)
                   .OnDelete(DeleteBehavior.Cascade);

            builder.HasIndex(e => new { e.StoreId, e.CreatedAt });
        }
    }

    public class MarketingEmailRecipientConfiguration : IEntityTypeConfiguration<MarketingEmailRecipient>
    {
        public void Configure(EntityTypeBuilder<MarketingEmailRecipient> builder)
        {
            builder.Property(r => r.Email).IsRequired().HasMaxLength(320);
            builder.Property(r => r.Name).IsRequired().HasMaxLength(200);
            builder.Property(r => r.LastError).HasMaxLength(300);

            // Claiming changes Pending to Sending; as a concurrency token, two workers can't both claim one recipient.
            builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();

            builder.HasOne<Customer>().WithMany().HasForeignKey(r => r.CustomerId).OnDelete(DeleteBehavior.Restrict);

            // The worker looks for recipients due now, across stores.
            builder.HasIndex(r => new { r.Status, r.NextAttemptAt });
        }
    }
}
