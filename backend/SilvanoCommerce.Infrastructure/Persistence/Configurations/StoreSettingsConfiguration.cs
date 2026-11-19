using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SilvanoCommerce.Application.Settings;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Infrastructure.Persistence.Configurations
{
    public class StoreSettingsConfiguration : IEntityTypeConfiguration<StoreSettings>
    {
        public void Configure(EntityTypeBuilder<StoreSettings> builder)
        {
            builder.Property(s => s.StoreName).IsRequired().HasMaxLength(100);
            builder.Property(s => s.HeroEyebrow).IsRequired().HasMaxLength(100);
            builder.Property(s => s.HeroHeadline).IsRequired().HasMaxLength(200);
            builder.Property(s => s.HeroSubtext).IsRequired().HasMaxLength(500);
            builder.Property(s => s.SearchPlaceholder).IsRequired().HasMaxLength(200);
            builder.Property(s => s.BusinessDescription).IsRequired().HasMaxLength(500);

            builder.Property(s => s.DropsLabel).HasMaxLength(HomepageSections.MaxDropsLabelLength);

            builder.Property(s => s.ContactEmail).HasMaxLength(StoreContactRules.MaxEmailLength);
            builder.Property(s => s.ContactPhone).HasMaxLength(StoreContactRules.MaxPhoneLength);
            builder.Property(s => s.WhatsAppNumber).HasMaxLength(StoreContactRules.MaxPhoneLength);
            builder.Property(s => s.Address).HasMaxLength(StoreContactRules.MaxAddressLength);
            builder.Property(s => s.InstagramUrl).HasMaxLength(StoreContactRules.MaxUrlLength);
            builder.Property(s => s.FacebookUrl).HasMaxLength(StoreContactRules.MaxUrlLength);
            builder.Property(s => s.TikTokUrl).HasMaxLength(StoreContactRules.MaxUrlLength);
            builder.Property(s => s.YouTubeUrl).HasMaxLength(StoreContactRules.MaxUrlLength);

            builder.Property(s => s.CollectionDetails).HasMaxLength(StoreFulfilmentSettings.MaxDetailsLength);
            builder.Property(s => s.DeliveryDetails).HasMaxLength(StoreFulfilmentSettings.MaxDetailsLength);

            builder.HasIndex(s => s.StoreId).IsUnique();
        }
    }
}
