using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Infrastructure.Persistence.Configurations
{
    public class StorePaymentConnectionConfiguration : IEntityTypeConfiguration<StorePaymentConnection>
    {
        public void Configure(EntityTypeBuilder<StorePaymentConnection> builder)
        {
            builder.Property(c => c.Provider).IsRequired().HasMaxLength(30);
            builder.Property(c => c.Settings).IsRequired().HasColumnType("jsonb");
            builder.Property(c => c.Secrets).IsRequired().HasColumnType("jsonb");
            builder.Property(c => c.WebhookId).HasMaxLength(200);

            // A store connects each gateway at most once.
            builder.HasIndex(c => new { c.StoreId, c.Provider }).IsUnique();
        }
    }
}
