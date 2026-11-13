using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Infrastructure.Persistence.Configurations
{
    public class StoreVideoConfiguration : IEntityTypeConfiguration<StoreVideo>
    {
        public void Configure(EntityTypeBuilder<StoreVideo> builder)
        {
            builder.Property(v => v.Title).IsRequired().HasMaxLength(200);
            // YouTube ids are 11 characters; only a validated id is ever stored.
            builder.Property(v => v.YouTubeVideoId).IsRequired().HasMaxLength(11);

            builder.HasIndex(v => new { v.StoreId, v.DisplayOrder });
        }
    }
}
