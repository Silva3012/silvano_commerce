using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Products;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Products
{
    public class ProductVariantServiceTests
    {
        private static IAppDbContext CreateContext(string dbName)
        {
            var options = new DbContextOptionsBuilder<TestDbContext>()
                .UseInMemoryDatabase(databaseName: dbName)
                .Options;

            return new TestDbContext(options);
        }

        private static Product SeedProduct(IAppDbContext dbContext)
        {
            var category = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };
            var product = new Product { Id = Guid.NewGuid(), Name = "Straight Bundle", Category = category, CategoryId = category.Id, BasePrice = 1200m, IsActive = true };
            dbContext.Categories.Add(category);
            dbContext.Products.Add(product);
            return product;
        }

        [Fact]
        public async Task CreateVariantAsync_CreatesVariant_WithZeroStockInventory()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var product = SeedProduct(dbContext);
            await dbContext.SaveChangesAsync();

            var sut = new ProductVariantService(dbContext);
            var request = new CreateVariantRequest("SB-14", "14\"", null, null, 1200m);

            var result = await sut.CreateVariantAsync(product.Id, request, CancellationToken.None);

            Assert.Equal("SB-14", result.Sku);
            Assert.True(result.IsActive);
            Assert.Equal(0, result.StockQuantity);

            var inventory = await dbContext.Inventories.SingleAsync(i => i.ProductVariantId == result.Id);
            Assert.Equal(0, inventory.Quantity);
        }

        [Fact]
        public async Task CreateVariantAsync_Throws_WhenProductDoesNotExist()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var sut = new ProductVariantService(dbContext);
            var request = new CreateVariantRequest("SB-14", "14\"", null, null, 1200m);

            await Assert.ThrowsAsync<KeyNotFoundException>(() => sut.CreateVariantAsync(Guid.NewGuid(), request, CancellationToken.None));
        }

        [Fact]
        public async Task CreateVariantAsync_Throws_WhenSkuAlreadyExists()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var product = SeedProduct(dbContext);
            var existingVariant = new ProductVariant { Id = Guid.NewGuid(), Product = product, ProductId = product.Id, Sku = "SB-14", Price = 1200m, IsActive = true };
            dbContext.ProductVariants.Add(existingVariant);
            await dbContext.SaveChangesAsync();

            var sut = new ProductVariantService(dbContext);
            var request = new CreateVariantRequest("SB-14", "18\"", null, null, 1500m);

            await Assert.ThrowsAsync<ValidationException>(() => sut.CreateVariantAsync(product.Id, request, CancellationToken.None));
        }

        [Fact]
        public async Task UpdateVariantAsync_UpdatesFields_PreservingStock()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var product = SeedProduct(dbContext);
            var variant = new ProductVariant { Id = Guid.NewGuid(), Product = product, ProductId = product.Id, Sku = "SB-14", Price = 1200m, IsActive = true };
            dbContext.ProductVariants.Add(variant);
            dbContext.Inventories.Add(new Inventory { Id = Guid.NewGuid(), ProductVariant = variant, ProductVariantId = variant.Id, Quantity = 25 });
            await dbContext.SaveChangesAsync();

            var sut = new ProductVariantService(dbContext);
            var request = new UpdateVariantRequest("SB-14-NEW", "16\"", "Natural Black", "Straight", 1350m);

            var result = await sut.UpdateVariantAsync(product.Id, variant.Id, request, CancellationToken.None);

            Assert.Equal("SB-14-NEW", result.Sku);
            Assert.Equal(1350m, result.Price);
            Assert.Equal(25, result.StockQuantity);
        }

        [Fact]
        public async Task UpdateVariantAsync_Throws_WhenVariantNotFoundForProduct()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var product = SeedProduct(dbContext);
            await dbContext.SaveChangesAsync();

            var sut = new ProductVariantService(dbContext);
            var request = new UpdateVariantRequest("SB-14", null, null, null, 1200m);

            await Assert.ThrowsAsync<KeyNotFoundException>(() => sut.UpdateVariantAsync(product.Id, Guid.NewGuid(), request, CancellationToken.None));
        }

        [Fact]
        public async Task DeactivateVariantAsync_SetsIsActiveFalse()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var product = SeedProduct(dbContext);
            var variant = new ProductVariant { Id = Guid.NewGuid(), Product = product, ProductId = product.Id, Sku = "SB-14", Price = 1200m, IsActive = true };
            dbContext.ProductVariants.Add(variant);
            await dbContext.SaveChangesAsync();

            var sut = new ProductVariantService(dbContext);
            await sut.DeactivateVariantAsync(product.Id, variant.Id, CancellationToken.None);

            var updated = await dbContext.ProductVariants.SingleAsync(v => v.Id == variant.Id);
            Assert.False(updated.IsActive);
        }

        [Fact]
        public async Task DeactivateVariantAsync_Throws_WhenVariantNotFoundForProduct()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var product = SeedProduct(dbContext);
            await dbContext.SaveChangesAsync();

            var sut = new ProductVariantService(dbContext);
            await Assert.ThrowsAsync<KeyNotFoundException>(() => sut.DeactivateVariantAsync(product.Id, Guid.NewGuid(), CancellationToken.None));
        }

        [Fact]
        public async Task ReactivateVariantAsync_SetsIsActiveTrue()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var product = SeedProduct(dbContext);
            var variant = new ProductVariant { Id = Guid.NewGuid(), Product = product, ProductId = product.Id, Sku = "SB-14", Price = 1200m, IsActive = false };
            dbContext.ProductVariants.Add(variant);
            await dbContext.SaveChangesAsync();

            var sut = new ProductVariantService(dbContext);
            await sut.ReactivateVariantAsync(product.Id, variant.Id, CancellationToken.None);

            var updated = await dbContext.ProductVariants.SingleAsync(v => v.Id == variant.Id);
            Assert.True(updated.IsActive);
        }

        [Fact]
        public async Task ReactivateVariantAsync_Throws_WhenVariantBelongsToAnotherProduct()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var product = SeedProduct(dbContext);
            var otherProduct = SeedProduct(dbContext);
            var variant = new ProductVariant { Id = Guid.NewGuid(), Product = product, ProductId = product.Id, Sku = "SB-14", Price = 1200m, IsActive = false };
            dbContext.ProductVariants.Add(variant);
            await dbContext.SaveChangesAsync();

            var sut = new ProductVariantService(dbContext);
            await Assert.ThrowsAsync<KeyNotFoundException>(() => sut.ReactivateVariantAsync(otherProduct.Id, variant.Id, CancellationToken.None));
        }
    }
}
