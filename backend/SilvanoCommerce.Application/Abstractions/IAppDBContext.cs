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
        Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    }
}