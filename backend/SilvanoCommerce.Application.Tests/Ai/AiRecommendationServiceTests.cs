using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Ai;
using SilvanoCommerce.Application.Products;
using SilvanoCommerce.Application.Settings;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Ai
{
    public class AiRecommendationServiceTests
    {
        private class FakeAiProvider(string response) : IAiProvider
        {
            public Task<string> GenerateStructuredOutputAsync(
                string systemPrompt, string userMessage, string jsonSchema, CancellationToken cancellationToken = default)
                => Task.FromResult(response);

            public Task<string> RunToolConversationAsync(
                string systemPrompt, string userMessage, List<AiToolDefinition> tools,
                Func<string, string, CancellationToken, Task<string>> executeToolAsync, CancellationToken cancellationToken = default)
                => throw new NotImplementedException();
        }

        private class ThrowingAiProvider : IAiProvider
        {
            public Task<string> GenerateStructuredOutputAsync(
                string systemPrompt, string userMessage, string jsonSchema, CancellationToken cancellationToken = default)
                => throw new InvalidOperationException("simulated provider failure");

            public Task<string> RunToolConversationAsync(
                string systemPrompt, string userMessage, List<AiToolDefinition> tools,
                Func<string, string, CancellationToken, Task<string>> executeToolAsync, CancellationToken cancellationToken = default)
                => throw new NotImplementedException();
        }

        private class NeverCalledAiProvider : IAiProvider
        {
            public Task<string> GenerateStructuredOutputAsync(
                string systemPrompt, string userMessage, string jsonSchema, CancellationToken cancellationToken = default)
                => throw new InvalidOperationException("provider should not have been called");

            public Task<string> RunToolConversationAsync(
                string systemPrompt, string userMessage, List<AiToolDefinition> tools,
                Func<string, string, CancellationToken, Task<string>> executeToolAsync, CancellationToken cancellationToken = default)
                => throw new NotImplementedException();
        }

        private static IAppDbContext CreateContext(string dbName)
        {
            var options = new DbContextOptionsBuilder<TestDbContext>()
                .UseInMemoryDatabase(databaseName: dbName)
                .Options;

            return new TestDbContext(options);
        }

        private static async Task<Product> SeedProductAsync(IAppDbContext dbContext, string name, string categoryName, decimal price = 1200m, bool isActive = true)
        {
            var category = new Category { Id = Guid.NewGuid(), Name = categoryName, IsActive = true };
            var product = new Product { Id = Guid.NewGuid(), Name = name, Category = category, CategoryId = category.Id, BasePrice = price, IsActive = isActive };
            var variant = new ProductVariant { Id = Guid.NewGuid(), Product = product, ProductId = product.Id, Sku = $"{name}-SKU", Price = price, IsActive = true };
            var inventory = new Inventory { Id = Guid.NewGuid(), ProductVariant = variant, ProductVariantId = variant.Id, Quantity = 10 };

            dbContext.Categories.Add(category);
            dbContext.Products.Add(product);
            dbContext.ProductVariants.Add(variant);
            dbContext.Inventories.Add(inventory);
            await dbContext.SaveChangesAsync();

            return product;
        }

        [Fact]
        public async Task RecommendAsync_ValidOutput_ReturnsRealProductsInOrder()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var source = await SeedProductAsync(dbContext, "Body Wave Bundle", "Bundles");
            var first = await SeedProductAsync(dbContext, "Straight Bundle", "Bundles");
            var second = await SeedProductAsync(dbContext, "Full Lace Wig", "Wigs");

            var provider = new FakeAiProvider($$"""{"productIds":["{{first.Id}}","{{second.Id}}"]}""");
            var sut = new AiRecommendationService(provider, new ProductService(dbContext), new StoreSettingsService(dbContext));

            var result = await sut.RecommendAsync(source.Id, CancellationToken.None);

            Assert.Equal(2, result.Count);
            Assert.Equal(first.Id, result[0].Id);
            Assert.Equal(second.Id, result[1].Id);
        }

        [Fact]
        public async Task RecommendAsync_IdOutsideCandidateSet_IsFilteredOut()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var source = await SeedProductAsync(dbContext, "Body Wave Bundle", "Bundles");
            var real = await SeedProductAsync(dbContext, "Straight Bundle", "Bundles");
            var fabricatedId = Guid.NewGuid();

            var provider = new FakeAiProvider($$"""{"productIds":["{{fabricatedId}}","{{real.Id}}"]}""");
            var sut = new AiRecommendationService(provider, new ProductService(dbContext), new StoreSettingsService(dbContext));

            var result = await sut.RecommendAsync(source.Id, CancellationToken.None);

            var dto = Assert.Single(result);
            Assert.Equal(real.Id, dto.Id);
        }

        [Fact]
        public async Task RecommendAsync_MoreThanThreeValidIds_IsCappedAtThree()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var source = await SeedProductAsync(dbContext, "Body Wave Bundle", "Bundles");
            var a = await SeedProductAsync(dbContext, "A", "Bundles");
            var b = await SeedProductAsync(dbContext, "B", "Wigs");
            var c = await SeedProductAsync(dbContext, "C", "Closures");
            var d = await SeedProductAsync(dbContext, "D", "Hair Care");

            var provider = new FakeAiProvider($$"""{"productIds":["{{a.Id}}","{{b.Id}}","{{c.Id}}","{{d.Id}}"]}""");
            var sut = new AiRecommendationService(provider, new ProductService(dbContext), new StoreSettingsService(dbContext));

            var result = await sut.RecommendAsync(source.Id, CancellationToken.None);

            Assert.Equal(3, result.Count);
            Assert.Equal([a.Id, b.Id, c.Id], result.Select(r => r.Id));
        }

        [Fact]
        public async Task RecommendAsync_NoOtherActiveProducts_ReturnsEmptyWithoutCallingProvider()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var source = await SeedProductAsync(dbContext, "Leave-In Conditioner", "Hair Care");

            var sut = new AiRecommendationService(new NeverCalledAiProvider(), new ProductService(dbContext), new StoreSettingsService(dbContext));

            var result = await sut.RecommendAsync(source.Id, CancellationToken.None);

            Assert.Empty(result);
        }

        [Fact]
        public async Task RecommendAsync_Throws_WhenProviderFails()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var source = await SeedProductAsync(dbContext, "Body Wave Bundle", "Bundles");
            await SeedProductAsync(dbContext, "Straight Bundle", "Bundles");

            var sut = new AiRecommendationService(new ThrowingAiProvider(), new ProductService(dbContext), new StoreSettingsService(dbContext));

            await Assert.ThrowsAsync<AiRecommendationUnavailableException>(() => sut.RecommendAsync(source.Id, CancellationToken.None));
        }

        [Fact]
        public async Task RecommendAsync_Throws_WhenOutputIsMalformedJson()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var source = await SeedProductAsync(dbContext, "Body Wave Bundle", "Bundles");
            await SeedProductAsync(dbContext, "Straight Bundle", "Bundles");

            var provider = new FakeAiProvider("not valid json");
            var sut = new AiRecommendationService(provider, new ProductService(dbContext), new StoreSettingsService(dbContext));

            await Assert.ThrowsAsync<AiRecommendationUnavailableException>(() => sut.RecommendAsync(source.Id, CancellationToken.None));
        }

        [Fact]
        public async Task RecommendAsync_Throws_WhenSourceProductNotFound()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var sut = new AiRecommendationService(new NeverCalledAiProvider(), new ProductService(dbContext), new StoreSettingsService(dbContext));

            await Assert.ThrowsAsync<KeyNotFoundException>(() => sut.RecommendAsync(Guid.NewGuid(), CancellationToken.None));
        }
    }
}
