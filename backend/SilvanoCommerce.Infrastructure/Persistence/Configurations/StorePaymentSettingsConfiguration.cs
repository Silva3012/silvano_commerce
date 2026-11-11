using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Infrastructure.Persistence.Configurations
{
    public class StorePaymentSettingsConfiguration : IEntityTypeConfiguration<StorePaymentSettings>
    {
        public void Configure(EntityTypeBuilder<StorePaymentSettings> builder)
        {
            builder.Property(s => s.Provider).IsRequired().HasMaxLength(30);
            builder.Property(s => s.MerchantId).IsRequired().HasMaxLength(50);
            // Encrypted values are much longer than the secrets themselves.
            builder.Property(s => s.ProtectedMerchantKey).IsRequired().HasMaxLength(1000);
            builder.Property(s => s.ProtectedPassphrase).HasMaxLength(1000);

            // One connected gateway per store.
            builder.HasIndex(s => s.StoreId).IsUnique();
        }
    }
}
