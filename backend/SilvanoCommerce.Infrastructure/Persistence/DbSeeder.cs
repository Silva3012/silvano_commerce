
using Microsoft.EntityFrameworkCore;

using SilvanoCommerce.Application.Auth;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Infrastructure.Persistence
{
    public static class DbSeeder
    {
        public static async Task SeedAsync(SilvanoCommerceDbContext db)
        {
            // Checked separately from the catalogue below so already-seeded dev databases still get
            // it. Matches the hair demo catalogue; non-dev environments have no row and fall back to
            // StoreSettingsService's business-agnostic defaults.
            if (!await db.StoreSettings.AnyAsync())
            {
                db.StoreSettings.Add(new StoreSettings
                {
                    Id = Guid.NewGuid(),
                    StoreName = "Silvano Commerce",
                    HeroEyebrow = "New season arrivals",
                    HeroHeadline = "Hair that holds its shape.",
                    HeroSubtext = "Quality hair products, sourced and sold with care.",
                    SearchPlaceholder = "Describe what you're looking for, e.g. straight black hair around 18 inches",
                    BusinessDescription = "a hair products e-commerce store",
                    UpdatedAt = DateTime.UtcNow,
                });
                await db.SaveChangesAsync();
            }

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

            var straightBundle = products[0];
            var bodyWaveBundle = products[1];
            var deepWaveClosure = products[2];
            var fullLaceWig = products[3];
            var leaveInConditioner = products[4];

            AddVariant(db, straightBundle, "SB-14", length: "14\"", price: 1200m, quantity: 40);
            AddVariant(db, straightBundle, "SB-18", length: "18\"", price: 1500m, quantity: 25);
            AddVariant(db, straightBundle, "SB-22", length: "22\"", price: 1800m, quantity: 12);

            AddVariant(db, bodyWaveBundle, "BW-14", length: "14\"", price: 1350m, quantity: 30);
            AddVariant(db, bodyWaveBundle, "BW-18", length: "18\"", price: 1650m, quantity: 18);
            AddVariant(db, bodyWaveBundle, "BW-22", length: "22\"", price: 1950m, quantity: 0);

            AddVariant(db, deepWaveClosure, "DWC-NB", colour: "Natural Black", price: 900m, quantity: 22);
            AddVariant(db, deepWaveClosure, "DWC-DB", colour: "Dark Brown", price: 950m, quantity: 15);

            AddVariant(db, fullLaceWig, "FLW-16", length: "16\"", price: 3200m, quantity: 8);
            AddVariant(db, fullLaceWig, "FLW-20", length: "20\"", price: 3800m, quantity: 3);

            AddVariant(db, leaveInConditioner, "LIC-STD", price: 180m, quantity: 60);

            // Sample orders are historical/demo records only - they deliberately do not
            // decrement the Inventory quantities seeded above, which were chosen to
            // demonstrate specific stock states (zero/low/ample) for earlier slices.
            var thandiwe = new Customer { Id = Guid.NewGuid(), Name = "Thandiwe Mokoena", Email = "thandiwe.mokoena@example.com", CreatedAt = DateTime.UtcNow.AddDays(-10) };
            var lerato = new Customer { Id = Guid.NewGuid(), Name = "Lerato Dlamini", Email = "lerato.dlamini@example.com", CreatedAt = DateTime.UtcNow.AddDays(-3) };
            db.Customers.AddRange(thandiwe, lerato);

            var straightBundle18 = db.ProductVariants.Local.Single(v => v.Sku == "SB-18");
            var fullLaceWig16 = db.ProductVariants.Local.Single(v => v.Sku == "FLW-16");
            var deepWaveClosureNb = db.ProductVariants.Local.Single(v => v.Sku == "DWC-NB");
            var leaveInConditionerStd = db.ProductVariants.Local.Single(v => v.Sku == "LIC-STD");

            AddOrder(db, thandiwe, OrderStatus.Completed, DateTime.UtcNow.AddDays(-10), (straightBundle18, 2));
            AddOrder(db, lerato, OrderStatus.Confirmed, DateTime.UtcNow.AddDays(-3), (fullLaceWig16, 1));
            AddOrder(db, thandiwe, OrderStatus.Pending, DateTime.UtcNow.AddDays(-1), (deepWaveClosureNb, 1), (leaveInConditionerStd, 1));

            await db.SaveChangesAsync();
        }

        /// <summary>
        /// Ensures one admin account exists, in every environment - idempotent, so it's safe to
        /// call on every startup. Separate from <see cref="SeedAsync"/> (the dev-only demo
        /// catalogue), which this environment's data should never get.
        /// </summary>
        public static async Task SeedAdminAsync(SilvanoCommerceDbContext db, IPasswordHasher hasher, string email, string password)
        {
            var normalised = email.Trim().ToLowerInvariant();
            if (await db.Users.AnyAsync(u => u.Email == normalised))
            {
                return;
            }

            db.Users.Add(new User
            {
                Id = Guid.NewGuid(),
                Email = normalised,
                PasswordHash = hasher.Hash(password),
                Role = UserRole.Admin,
                CreatedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        }

        private static void AddOrder(
            SilvanoCommerceDbContext db,
            Customer customer,
            OrderStatus status,
            DateTime createdAt,
            params (ProductVariant Variant, int Quantity)[] items)
        {
            var orderItems = items.Select(i => new OrderItem
            {
                Id = Guid.NewGuid(),
                ProductVariant = i.Variant,
                Quantity = i.Quantity,
                UnitPrice = i.Variant.Price,
                Subtotal = i.Variant.Price * i.Quantity,
            }).ToList();

            var order = new Order
            {
                Id = Guid.NewGuid(),
                Customer = customer,
                Status = status,
                TotalAmount = orderItems.Sum(i => i.Subtotal),
                CreatedAt = createdAt,
                UpdatedAt = createdAt,
                Items = orderItems,
            };

            db.Orders.Add(order);
        }

        private static void AddVariant(
            SilvanoCommerceDbContext db,
            Product product,
            string sku,
            decimal price,
            int quantity,
            string? length = null,
            string? colour = null,
            string? texture = null)
        {
            var variant = new ProductVariant
            {
                Id = Guid.NewGuid(),
                Product = product,
                Sku = sku,
                Length = length,
                Colour = colour,
                Texture = texture,
                Price = price,
                IsActive = true
            };

            db.ProductVariants.Add(variant);
            db.Inventories.Add(new Inventory
            {
                Id = Guid.NewGuid(),
                ProductVariant = variant,
                Quantity = quantity,
                UpdatedAt = DateTime.UtcNow
            });
        }
    }
}