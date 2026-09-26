using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Products;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Products
{
    public class ProductServiceTests
    {
        private static IAppDbContext CreateContext(string dbName)
        {
            var options = new DbContextOptionsBuilder<TestDbContext>()
                .UseInMemoryDatabase(databaseName: dbName)
                .Options;

            var context = new TestDbContext(options);
            return context;
        }

        [Fact]
        public async Task GetAllProductsAsync_ExcludesInactiveProducts()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());

            var category = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };

            var activeProduct = new Product
            {
                Id = Guid.NewGuid(),
                Name = "Straight Bundle",
                Category = category,
                CategoryId = category.Id,
                BasePrice = 1200m,
                IsActive = true
            };

            var inactiveProduct = new Product
            {
                Id = Guid.NewGuid(),
                Name = "Discontinued Bundle",
                Category = category,
                CategoryId = category.Id,
                BasePrice = 1200m,
                IsActive = false
            };

            dbContext.Categories.Add(category);
            dbContext.Products.AddRange(activeProduct, inactiveProduct);
            await dbContext.SaveChangesAsync();

            var sut = new ProductService(dbContext);

            // Act
            var result = await sut.GetAllProductsAsync(CancellationToken.None);

            // Assert
            Assert.Single(result);
            Assert.Equal(activeProduct.Id, result[0].Id);
        }

        [Fact]
        public async Task GetAllProductsAsync_MapsProductFieldsCorrectly()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());

            var category = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };

            var product = new Product
            {
                Id = Guid.NewGuid(),
                Name = "Straight Bundle",
                Description = "100% virgin human hair, straight texture.",
                Category = category,
                CategoryId = category.Id,
                BasePrice = 1200m,
                IsActive = true
            };

            dbContext.Categories.Add(category);
            dbContext.Products.Add(product);
            await dbContext.SaveChangesAsync();

            var sut = new ProductService(dbContext);

            // Act
            var result = await sut.GetAllProductsAsync(CancellationToken.None);

            // Assert
            var dto = Assert.Single(result);
            Assert.Equal(product.Id, dto.Id);
            Assert.Equal(product.Name, dto.Name);
            Assert.Equal(product.Description, dto.Description);
            Assert.Equal(product.BasePrice, dto.BasePrice);
            Assert.Equal(category.Id, dto.CategoryId);
            Assert.Equal(category.Name, dto.CategoryName);
            Assert.Equal(product.IsActive, dto.IsActive);
        }

        [Fact]
        public async Task GetProductByIdAsync_ReturnsProduct_WhenExists()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());

            var category = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };

            var product = new Product
            {
                Id = Guid.NewGuid(),
                Name = "Straight Bundle",
                Description = "100% virgin human hair, straight texture.",
                Category = category,
                CategoryId = category.Id,
                BasePrice = 1200m,
                IsActive = true
            };

            dbContext.Categories.Add(category);
            dbContext.Products.Add(product);
            await dbContext.SaveChangesAsync();

            var sut = new ProductService(dbContext);

            // Act
            var result = await sut.GetProductByIdAsync(product.Id, CancellationToken.None);

            // Assert
            Assert.NotNull(result);
            Assert.Equal(product.Id, result.Id);
            Assert.Equal(product.Name, result.Name);
            Assert.Equal(category.Id, result.CategoryId);
            Assert.Equal(category.Name, result.CategoryName);
        }

        [Fact]
        public async Task GetProductByIdAsync_ReturnsNull_WhenNotFound()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var sut = new ProductService(dbContext);

            // Act
            var result = await sut.GetProductByIdAsync(Guid.NewGuid(), CancellationToken.None);

            // Assert
            Assert.Null(result);
        }
    }
}