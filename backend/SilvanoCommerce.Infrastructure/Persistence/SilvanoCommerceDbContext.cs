using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Infrastructure.Persistence
{
    public class SilvanoCommerceDbContext : DbContext, IAppDbContext
    {
        public SilvanoCommerceDbContext(DbContextOptions<SilvanoCommerceDbContext> options) : base(options) { }

        public DbSet<Category> Categories => Set<Category>();
        public DbSet<Product> Products => Set<Product>();
        public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();
        public DbSet<Inventory> Inventories => Set<Inventory>();
        public DbSet<Customer> Customers => Set<Customer>();
        public DbSet<Order> Orders => Set<Order>();
        public DbSet<OrderItem> OrderItems => Set<OrderItem>();
        public DbSet<User> Users => Set<User>();
        public DbSet<StoreSettings> StoreSettings => Set<StoreSettings>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(SilvanoCommerceDbContext).Assembly);
        }
    }
}