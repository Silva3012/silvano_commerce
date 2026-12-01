using System.Reflection;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Infrastructure.Persistence
{
    public class SilvanoCommerceDbContext : DbContext, IAppDbContext, IDataProtectionKeyContext
    {
        private readonly ITenantContext _tenant;

        public SilvanoCommerceDbContext(DbContextOptions<SilvanoCommerceDbContext> options, ITenantContext tenant) : base(options)
        {
            _tenant = tenant;
        }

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

        // ASP.NET Core Data Protection's keys (they encrypt stored gateway credentials). Platform-wide, not store-owned.
        public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

        // Read by the global query filters per query. Guid.Empty when no store is set, which no row
        // has - so an un-scoped context sees nothing rather than everything (fail closed).
        public Guid CurrentStoreId => _tenant.StoreId ?? Guid.Empty;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(SilvanoCommerceDbContext).Assembly);

            // Every store-owned entity gets the same FK + filter, discovered rather than listed, so a
            // new store-owned entity can't be added without isolation.
            var configure = typeof(SilvanoCommerceDbContext).GetMethod(nameof(ConfigureStoreOwned), BindingFlags.NonPublic | BindingFlags.Instance)!;
            foreach (var entityType in modelBuilder.Model.GetEntityTypes().Where(t => typeof(IStoreOwned).IsAssignableFrom(t.ClrType)).ToList())
            {
                configure.MakeGenericMethod(entityType.ClrType).Invoke(this, [modelBuilder]);
            }
        }

        private void ConfigureStoreOwned<T>(ModelBuilder modelBuilder) where T : class, IStoreOwned
        {
            modelBuilder.Entity<T>()
                .HasOne<Store>()
                .WithMany()
                .HasForeignKey(e => e.StoreId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<T>().HasQueryFilter(e => e.StoreId == CurrentStoreId);
        }

        public void ClearChangeTracker() => ChangeTracker.Clear();

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            ApplyStoreScope();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            ApplyStoreScope();
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        // New rows are stamped with the current store; any write to a row of a different store is
        // refused outright. Filters already stop reads from crossing stores - this stops writes.
        private void ApplyStoreScope()
        {
            foreach (var entry in ChangeTracker.Entries<IStoreOwned>())
            {
                if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                {
                    continue;
                }

                var storeId = _tenant.StoreId
                    ?? throw new InvalidOperationException(
                        $"Cannot save {entry.Entity.GetType().Name}: no store is set for this operation.");

                if (entry.State == EntityState.Added && entry.Entity.StoreId == Guid.Empty)
                {
                    entry.Entity.StoreId = storeId;
                }

                if (entry.Entity.StoreId != storeId)
                {
                    throw new InvalidOperationException(
                        $"Refused to save {entry.Entity.GetType().Name}: it belongs to a different store than the current one.");
                }
            }
        }
    }
}
