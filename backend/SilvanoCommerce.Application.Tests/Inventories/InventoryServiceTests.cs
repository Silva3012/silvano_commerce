using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Inventories;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Inventories
{
    public class InventoryServiceTests
    {
        private static IAppDbContext CreateContext(string dbName)
        {
            var options = new DbContextOptionsBuilder<TestDbContext>()
                .UseInMemoryDatabase(databaseName: dbName)
                .Options;

            return new TestDbContext(options);
        }

        private static ProductVariant SeedVariant(IAppDbContext dbContext, string sku, int quantity, bool isActive = true)
        {
            var category = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };
            var product = new Product { Id = Guid.NewGuid(), Name = "Straight Bundle", Category = category, CategoryId = category.Id, BasePrice = 1200m, IsActive = true };
            var variant = new ProductVariant { Id = Guid.NewGuid(), Product = product, ProductId = product.Id, Sku = sku, Price = 1200m, IsActive = isActive };
            var inventory = new Inventory { Id = Guid.NewGuid(), ProductVariant = variant, ProductVariantId = variant.Id, Quantity = quantity, UpdatedAt = DateTime.UtcNow };

            dbContext.Categories.Add(category);
            dbContext.Products.Add(product);
            dbContext.ProductVariants.Add(variant);
            dbContext.Inventories.Add(inventory);

            return variant;
        }

        [Fact]
        public async Task GetAllInventoryAsync_ReturnsAllActiveVariants_OrderedByQuantityAscending()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            SeedVariant(dbContext, "SB-14", quantity: 40);
            SeedVariant(dbContext, "SB-18", quantity: 3);
            SeedVariant(dbContext, "SB-22", quantity: 12);
            await dbContext.SaveChangesAsync();

            var sut = new InventoryService(dbContext);
            var result = await sut.GetAllInventoryAsync(lowStockOnly: false, CancellationToken.None);

            Assert.Equal(3, result.Count);
            Assert.Equal("SB-18", result[0].Sku);
            Assert.Equal("SB-22", result[1].Sku);
            Assert.Equal("SB-14", result[2].Sku);
        }

        [Fact]
        public async Task GetAllInventoryAsync_ExcludesInactiveVariants()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            SeedVariant(dbContext, "SB-14", quantity: 40, isActive: true);
            SeedVariant(dbContext, "SB-OLD", quantity: 0, isActive: false);
            await dbContext.SaveChangesAsync();

            var sut = new InventoryService(dbContext);
            var result = await sut.GetAllInventoryAsync(lowStockOnly: false, CancellationToken.None);

            Assert.Single(result);
            Assert.Equal("SB-14", result[0].Sku);
        }

        [Fact]
        public async Task GetAllInventoryAsync_LowStockOnly_FiltersToThresholdOrBelow()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            SeedVariant(dbContext, "SB-14", quantity: 40);
            SeedVariant(dbContext, "SB-18", quantity: 5);
            SeedVariant(dbContext, "SB-22", quantity: 6);
            await dbContext.SaveChangesAsync();

            var sut = new InventoryService(dbContext);
            var result = await sut.GetAllInventoryAsync(lowStockOnly: true, CancellationToken.None);

            Assert.Single(result);
            Assert.Equal("SB-18", result[0].Sku);
        }

        [Fact]
        public async Task UpdateStockAsync_SetsAbsoluteQuantity()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var variant = SeedVariant(dbContext, "SB-14", quantity: 40);
            await dbContext.SaveChangesAsync();

            var sut = new InventoryService(dbContext);
            var result = await sut.UpdateStockAsync(variant.Id, new UpdateStockRequest(15), CancellationToken.None);

            Assert.Equal(15, result.Quantity);

            var updated = await dbContext.Inventories.SingleAsync(i => i.ProductVariantId == variant.Id);
            Assert.Equal(15, updated.Quantity);
        }

        [Fact]
        public async Task UpdateStockAsync_Throws_WhenVariantNotFound()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var sut = new InventoryService(dbContext);

            await Assert.ThrowsAsync<KeyNotFoundException>(() => sut.UpdateStockAsync(Guid.NewGuid(), new UpdateStockRequest(10), CancellationToken.None));
        }
    }
}
