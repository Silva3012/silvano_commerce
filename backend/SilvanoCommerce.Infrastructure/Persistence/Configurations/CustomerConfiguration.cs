using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Infrastructure.Persistence.Configurations
{
    public class CustomerConfiguration : IEntityTypeConfiguration<Customer>
    {
        public void Configure(EntityTypeBuilder<Customer> builder)
        {
            builder.Property(c => c.Name).IsRequired().HasMaxLength(200);
            builder.Property(c => c.Email).IsRequired().HasMaxLength(320);
            builder.Property(c => c.Phone).HasMaxLength(SilvanoCommerce.Application.Orders.PhoneNumbers.MaxLength);
            builder.Property(c => c.PasswordHash).HasMaxLength(500);
            builder.Ignore(c => c.HasMarketingConsent);

            builder.HasIndex(c => new { c.StoreId, c.Email }).IsUnique();
        }
    }
}
