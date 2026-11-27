using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Tests
{
    public class TestDbContext : DbContext, IAppDbContext
    {
        public TestDbContext(DbContextOptions<TestDbContext> options) : base(options) { }

        public DbSet<Category> Categories => Set<Category>();
        public DbSet<Product> Products => Set<Product>();
        public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();
        public DbSet<Inventory> Inventories => Set<Inventory>();
        public DbSet<Customer> Customers => Set<Customer>();
        public DbSet<Order> Orders => Set<Order>();
        public DbSet<OrderItem> OrderItems => Set<OrderItem>();
        public DbSet<User> Users => Set<User>();
        public DbSet<StoreSettings> StoreSettings => Set<StoreSettings>();
        public DbSet<Store> Stores => Set<Store>();
        public DbSet<OneTimeToken> OneTimeTokens => Set<OneTimeToken>();
        public DbSet<StorePaymentConnection> StorePaymentConnections => Set<StorePaymentConnection>();
        public DbSet<StoreVideo> StoreVideos => Set<StoreVideo>();
        public DbSet<StorePolicy> StorePolicies => Set<StorePolicy>();
        public DbSet<Drop> Drops => Set<Drop>();
        public DbSet<MarketingEmail> MarketingEmails => Set<MarketingEmail>();
        public DbSet<MarketingEmailRecipient> MarketingEmailRecipients => Set<MarketingEmailRecipient>();

        public void ClearChangeTracker() => ChangeTracker.Clear();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // As in the real context: a delivery address is part of its order, not a table of its own.
            modelBuilder.Entity<Order>().OwnsOne(o => o.DeliveryAddress);
        }
    }
}
