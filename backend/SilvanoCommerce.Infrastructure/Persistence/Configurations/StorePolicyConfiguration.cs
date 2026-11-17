using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SilvanoCommerce.Application.StorePolicies;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Infrastructure.Persistence.Configurations
{
    public class StorePolicyConfiguration : IEntityTypeConfiguration<StorePolicy>
    {
        public void Configure(EntityTypeBuilder<StorePolicy> builder)
        {
            builder.Property(p => p.Kind).HasConversion<string>().HasMaxLength(20);
            builder.Property(p => p.Body).IsRequired().HasMaxLength(StorePolicyService.MaxBodyLength);

            // One policy of each kind per store.
            builder.HasIndex(p => new { p.StoreId, p.Kind }).IsUnique();
        }
    }
}
