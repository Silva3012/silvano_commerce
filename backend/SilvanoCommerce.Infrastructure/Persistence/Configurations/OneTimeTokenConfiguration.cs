using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Infrastructure.Persistence.Configurations
{
    public class OneTimeTokenConfiguration : IEntityTypeConfiguration<OneTimeToken>
    {
        public void Configure(EntityTypeBuilder<OneTimeToken> builder)
        {
            builder.HasKey(t => t.Id);
            builder.Property(t => t.Purpose).HasConversion<string>().HasMaxLength(50);
            // SHA-256 as lowercase hex.
            builder.Property(t => t.TokenHash).IsRequired().HasMaxLength(64);
            builder.HasIndex(t => t.TokenHash).IsUnique();
            builder.HasIndex(t => new { t.Purpose, t.SubjectId });

            // Redeeming sets UsedAt; as a concurrency token, two simultaneous redemptions of the same
            // link can't both succeed - the second save fails because UsedAt is no longer null.
            builder.Property(t => t.UsedAt).IsConcurrencyToken();

            builder.HasOne<Store>().WithMany().HasForeignKey(t => t.StoreId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
