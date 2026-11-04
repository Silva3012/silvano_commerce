using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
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

            builder.HasIndex(s => s.StoreId).IsUnique();
        }
    }
}
