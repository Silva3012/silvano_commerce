using System;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Images;
using SilvanoCommerce.Application.Products;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Products
{
    public class ProductImageServiceTests
    {
        private class FakeImageStorage : IImageStorage
        {
            public int UploadCalls { get; private set; }
            public int DeleteCalls { get; private set; }
            public string? LastDeletedUrl { get; private set; }

            public Task<string> UploadAsync(Guid productId, Stream content, string contentType, string fileName, CancellationToken cancellationToken)
            {
                UploadCalls++;
                return Task.FromResult($"https://fake.blob.local/product-images/{productId}/{Guid.NewGuid()}.jpg");
            }

            public Task DeleteAsync(string imageUrl, CancellationToken cancellationToken)
            {
                DeleteCalls++;
                LastDeletedUrl = imageUrl;
                return Task.CompletedTask;
            }
        }

        private static IAppDbContext CreateContext(string dbName)
        {
            var options = new DbContextOptionsBuilder<TestDbContext>()
                .UseInMemoryDatabase(databaseName: dbName)
                .Options;

            return new TestDbContext(options);
        }

        private static async Task<Product> SeedProductAsync(IAppDbContext dbContext)
        {
            var category = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };
            var product = new Product
            {
                Id = Guid.NewGuid(),
                Name = "Straight Bundle",
                Category = category,
                CategoryId = category.Id,
                BasePrice = 1200m,
                IsActive = true
            };

            dbContext.Categories.Add(category);
            dbContext.Products.Add(product);
            await dbContext.SaveChangesAsync();
            return product;
        }

        [Fact]
        public async Task UploadProductImageAsync_SetsImageUrl_ForAllowedContentType()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var product = await SeedProductAsync(dbContext);
            var storage = new FakeImageStorage();
            var sut = new ProductImageService(dbContext, storage);

            var result = await sut.UploadProductImageAsync(product.Id, new MemoryStream([1, 2, 3]), "image/jpeg", "photo.jpg", CancellationToken.None);

            Assert.NotNull(result.ImageUrl);
            Assert.Equal(1, storage.UploadCalls);
            Assert.Equal(0, storage.DeleteCalls);

            var updated = await dbContext.Products.SingleAsync(p => p.Id == product.Id);
            Assert.Equal(result.ImageUrl, updated.ImageUrl);
        }

        [Fact]
        public async Task UploadProductImageAsync_DeletesOldBlob_WhenReplacingAnExistingImage()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var product = await SeedProductAsync(dbContext);
            var storage = new FakeImageStorage();
            var sut = new ProductImageService(dbContext, storage);

            await sut.UploadProductImageAsync(product.Id, new MemoryStream([1]), "image/png", "a.png", CancellationToken.None);
            await sut.UploadProductImageAsync(product.Id, new MemoryStream([2]), "image/png", "b.png", CancellationToken.None);

            Assert.Equal(2, storage.UploadCalls);
            Assert.Equal(1, storage.DeleteCalls);
        }

        [Fact]
        public async Task UploadProductImageAsync_RejectsUnsupportedContentType()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var product = await SeedProductAsync(dbContext);
            var storage = new FakeImageStorage();
            var sut = new ProductImageService(dbContext, storage);

            await Assert.ThrowsAsync<ValidationException>(() =>
                sut.UploadProductImageAsync(product.Id, new MemoryStream([1]), "application/pdf", "doc.pdf", CancellationToken.None));

            Assert.Equal(0, storage.UploadCalls);
        }

        [Fact]
        public async Task UploadProductImageAsync_ThrowsNotFound_ForNonexistentProduct()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var storage = new FakeImageStorage();
            var sut = new ProductImageService(dbContext, storage);

            await Assert.ThrowsAsync<KeyNotFoundException>(() =>
                sut.UploadProductImageAsync(Guid.NewGuid(), new MemoryStream([1]), "image/jpeg", "a.jpg", CancellationToken.None));
        }

        [Fact]
        public async Task RemoveProductImageAsync_ClearsImageUrl_AndDeletesBlob()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var product = await SeedProductAsync(dbContext);
            var storage = new FakeImageStorage();
            var sut = new ProductImageService(dbContext, storage);
            await sut.UploadProductImageAsync(product.Id, new MemoryStream([1]), "image/jpeg", "a.jpg", CancellationToken.None);

            await sut.RemoveProductImageAsync(product.Id, CancellationToken.None);

            var updated = await dbContext.Products.SingleAsync(p => p.Id == product.Id);
            Assert.Null(updated.ImageUrl);
            Assert.Equal(1, storage.DeleteCalls);
        }

        [Fact]
        public async Task RemoveProductImageAsync_IsANoOp_WhenProductHasNoImage()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var product = await SeedProductAsync(dbContext);
            var storage = new FakeImageStorage();
            var sut = new ProductImageService(dbContext, storage);

            await sut.RemoveProductImageAsync(product.Id, CancellationToken.None);

            Assert.Equal(0, storage.DeleteCalls);
        }

        [Fact]
        public async Task RemoveProductImageAsync_ThrowsNotFound_ForNonexistentProduct()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var storage = new FakeImageStorage();
            var sut = new ProductImageService(dbContext, storage);

            await Assert.ThrowsAsync<KeyNotFoundException>(() =>
                sut.RemoveProductImageAsync(Guid.NewGuid(), CancellationToken.None));
        }
    }
}
