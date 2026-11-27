using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Abstractions
{
    public interface IAppDbContext
    {
        DbSet<Category> Categories { get; }
        DbSet<Product> Products { get; }
        DbSet<ProductVariant> ProductVariants { get; }
        DbSet<Inventory> Inventories { get; }
        DbSet<Customer> Customers { get; }
        DbSet<Order> Orders { get; }
        DbSet<OrderItem> OrderItems { get; }
        DbSet<User> Users { get; }
        DbSet<StoreSettings> StoreSettings { get; }
        DbSet<Store> Stores { get; }
        DbSet<OneTimeToken> OneTimeTokens { get; }
        DbSet<StorePaymentConnection> StorePaymentConnections { get; }
        DbSet<StoreVideo> StoreVideos { get; }
        DbSet<StorePolicy> StorePolicies { get; }
        DbSet<Drop> Drops { get; }
        DbSet<MarketingEmail> MarketingEmails { get; }
        DbSet<MarketingEmailRecipient> MarketingEmailRecipients { get; }
        Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

        /// <summary>Forgets every loaded entity, so a retried operation reads everything fresh.</summary>
        void ClearChangeTracker();
    }
}