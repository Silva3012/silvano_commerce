using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Infrastructure.Persistence.Configurations
{
    public class StoreConfiguration : IEntityTypeConfiguration<Store>
    {
        public void Configure(EntityTypeBuilder<Store> builder)
        {
            builder.Property(s => s.Slug).IsRequired().HasMaxLength(63);
            builder.Property(s => s.Name).IsRequired().HasMaxLength(100);
            builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(30);

            builder.HasIndex(s => s.Slug).IsUnique();
        }
    }
}
