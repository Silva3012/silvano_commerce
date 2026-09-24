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

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(SilvanoCommerceDbContext).Assembly);
        }
    }
}