
using Microsoft.EntityFrameworkCore;

using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Infrastructure.Persistence
{
    public static class DbSeeder
    {
        public static async Task SeedAsync(SilvanoCommerceDbContext db)
        {
            if (await db.Categories.AnyAsync())
            {
                return; // already seeded
            }

            var wigs = new Category { Id = Guid.NewGuid(), Name = "Wigs", IsActive = true };
            var bundles = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };
            var closures = new Category { Id = Guid.NewGuid(), Name = "Closures & Frontals", IsActive = true };
            var careProducts = new Category { Id = Guid.NewGuid(), Name = "Hair Care", IsActive = true };

            db.Categories.AddRange(wigs, bundles, closures, careProducts);

            var products = new List<Product>
        {
            new()
            {
                Id = Guid.NewGuid(),
                Name = "Straight Bundle",
                Description = "100% virgin human hair, straight texture.",
                Category = bundles,
                BasePrice = 1200m,
                IsActive = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Name = "Body Wave Bundle",
                Description = "100% virgin human hair, body wave texture.",
                Category = bundles,
                BasePrice = 1350m,
                IsActive = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Name = "Deep Wave Closure",
                Description = "4x4 lace closure, deep wave texture.",
                Category = closures,
                BasePrice = 900m,
                IsActive = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Name = "Full Lace Wig",
                Description = "Pre-plucked, natural hairline.",
                Category = wigs,
                BasePrice = 3200m,
                IsActive = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Name = "Leave-In Conditioner",
                Description = "For human hair extensions and wigs.",
                Category = careProducts,
                BasePrice = 180m,
                IsActive = true
            },
        };

            db.Products.AddRange(products);

            await db.SaveChangesAsync();
        }
    }
}