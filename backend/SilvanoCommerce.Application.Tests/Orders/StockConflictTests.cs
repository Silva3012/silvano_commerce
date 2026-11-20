using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Inventories;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Orders
{
    /// <summary>
    /// What the stock code does when a save loses a race. The real race (Postgres xmin) is proven in the integration
    /// suite; here a context fails its next saves on purpose, the way a stale row version does.
    /// </summary>
    public class StockConflictTests
    {
        /// <summary>Fails the next <see cref="ConflictsLeft"/> saves with a concurrency exception, then saves normally.</summary>
        private sealed class ClashingDbContext(DbContextOptions<TestDbContext> options) : TestDbContext(options)
        {
            public int ConflictsLeft { get; set; }
            public int Saves { get; private set; }

            public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
            {
                Saves++;
                if (ConflictsLeft > 0)
                {
                    ConflictsLeft--;
                    throw new DbUpdateConcurrencyException("Stock changed since it was read.");
                }
                return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            }
        }

        private static ClashingDbContext CreateContext() =>
            new(new DbContextOptionsBuilder<TestDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

        private static async Task<ProductVariant> SeedAsync(ClashingDbContext db, int stock, string? colour = "Black", string? size = "M")
        {
            var category = new Category { Id = Guid.NewGuid(), Name = "Tops", IsActive = true };
            var product = new Product { Id = Guid.NewGuid(), Name = "Linen Shirt", Category = category, CategoryId = category.Id, BasePrice = 450m, IsActive = true };
            var variant = new ProductVariant { Id = Guid.NewGuid(), Product = product, ProductId = product.Id, Sku = "LS-BLK-M", Colour = colour, Size = size, Price = 450m, IsActive = true };
            db.AddRange(category, product, variant, new Inventory { Id = Guid.NewGuid(), ProductVariant = variant, ProductVariantId = variant.Id, Quantity = stock });
            await db.SaveChangesAsync();
            db.ClearChangeTracker();
            return variant;
        }

        private static CreateOrderRequest Order(ProductVariant variant, int quantity = 1) =>
            new("Thandi", "thandi@example.com", [new CreateOrderItemRequest(variant.Id, quantity)], "082 123 4567");

        private static async Task<int> StockAsync(ClashingDbContext db, Guid variantId) =>
            (await db.Inventories.AsNoTracking().SingleAsync(i => i.ProductVariantId == variantId)).Quantity;

        [Fact]
        public async Task AnOrderForMoreThanIsLeft_SaysHowManyAreLeft()
        {
            var db = CreateContext();
            var variant = await SeedAsync(db, stock: 2);

            var ex = await Assert.ThrowsAsync<StockConflictException>(() => new OrderService(db).CreateOrderAsync(Order(variant, 3)));

            Assert.Equal("Sorry, only 2 of Linen Shirt (Black / M) left.", ex.Message);
        }

        [Fact]
        public async Task AnOrderForASoldOutItem_SaysItJustSoldOut()
        {
            var db = CreateContext();
            var variant = await SeedAsync(db, stock: 0);

            var ex = await Assert.ThrowsAsync<StockConflictException>(() => new OrderService(db).CreateOrderAsync(Order(variant)));

            Assert.Equal("Sorry, Linen Shirt (Black / M) just sold out.", ex.Message);
        }

        [Fact]
        public async Task AnOrderThatClashedOnce_IsRetriedFromAFreshRead_AndTakesStockOnce()
        {
            var db = CreateContext();
            var variant = await SeedAsync(db, stock: 5);
            db.ConflictsLeft = 1;
            var savesBefore = db.Saves;

            var order = await new OrderService(db).CreateOrderAsync(Order(variant, 2));

            Assert.Equal(savesBefore + 2, db.Saves); // the save that clashed, then the retry's
            Assert.Equal(3, await StockAsync(db, variant.Id));
            Assert.Equal(order.Id, (await db.Orders.SingleAsync()).Id);
        }

        [Fact]
        public async Task AnOrderThatKeepsClashing_GivesUpWithABusyMessage_AndSavesNothing()
        {
            var db = CreateContext();
            var variant = await SeedAsync(db, stock: 5);
            db.ConflictsLeft = StockConflictException.MaxAttempts;

            var ex = await Assert.ThrowsAsync<StockConflictException>(() => new OrderService(db).CreateOrderAsync(Order(variant)));

            Assert.Equal(StockConflictException.Busy, ex.Message);
            Assert.Equal(5, await StockAsync(db, variant.Id));
            Assert.Empty(await db.Orders.ToListAsync());
        }

        [Fact]
        public async Task ACancelThatClashed_IsRetried_AndGivesStockBackOnce()
        {
            var db = CreateContext();
            var variant = await SeedAsync(db, stock: 5);
            var orders = new OrderService(db);
            var order = await orders.CreateOrderAsync(Order(variant, 2));
            db.ClearChangeTracker();
            db.ConflictsLeft = 1;

            var cancelled = await orders.UpdateOrderStatusAsync(order.Id, "Cancelled");

            Assert.Equal("Cancelled", cancelled.Status);
            Assert.Equal(5, await StockAsync(db, variant.Id));
        }

        [Fact]
        public async Task AnAdminStockChangeThatClashed_IsNotRetried_AndSaysToReload()
        {
            var db = CreateContext();
            var variant = await SeedAsync(db, stock: 5);
            db.ConflictsLeft = 1;
            var savesBefore = db.Saves;

            var ex = await Assert.ThrowsAsync<StockConflictException>(
                () => new InventoryService(db).UpdateStockAsync(variant.Id, new UpdateStockRequest(10)));

            Assert.Contains("changed while saving", ex.Message);
            Assert.Equal(savesBefore + 1, db.Saves);
            Assert.Equal(5, await StockAsync(db, variant.Id));
        }
    }
}
