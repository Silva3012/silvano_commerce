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
    public class AiSearchServiceTests
    {
        private class FakeAiProvider(string response) : IAiProvider
        {
            public string? LastSystemPrompt { get; private set; }

            public Task<string> GenerateStructuredOutputAsync(
                string systemPrompt, string userMessage, string jsonSchema, CancellationToken cancellationToken = default)
            {
                LastSystemPrompt = systemPrompt;
                return Task.FromResult(response);
            }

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

        private static IAppDbContext CreateContext(string dbName)
        {
            var options = new DbContextOptionsBuilder<TestDbContext>()
                .UseInMemoryDatabase(databaseName: dbName)
                .Options;

            return new TestDbContext(options);
        }

        private static async Task<Product> SeedProductAsync(IAppDbContext dbContext, string categoryName, int stockQuantity = 10)
        {
            var category = new Category { Id = Guid.NewGuid(), Name = categoryName, IsActive = true };
            var product = new Product { Id = Guid.NewGuid(), Name = "Straight Bundle", Category = category, CategoryId = category.Id, BasePrice = 1200m, IsActive = true };
            var variant = new ProductVariant { Id = Guid.NewGuid(), Product = product, ProductId = product.Id, Sku = "SB-14", Price = 1200m, IsActive = true };
            var inventory = new Inventory { Id = Guid.NewGuid(), ProductVariant = variant, ProductVariantId = variant.Id, Quantity = stockQuantity };

            dbContext.Categories.Add(category);
            dbContext.Products.Add(product);
            dbContext.ProductVariants.Add(variant);
            dbContext.Inventories.Add(inventory);
            await dbContext.SaveChangesAsync();

            return product;
        }

        private const string EmptyCriteria =
            """{"category":null,"colour":null,"texture":null,"minLength":null,"maxLength":null,"maxPrice":null}""";

        [Fact]
        public async Task SearchAsync_NoStoreSettings_PromptUsesGenericDescription()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var provider = new FakeAiProvider(EmptyCriteria);
            var sut = new AiSearchService(provider, new ProductService(dbContext), new StoreSettingsService(dbContext));

            await sut.SearchAsync("anything", CancellationToken.None);

            Assert.Contains(StoreSettingsService.Defaults.BusinessDescription, provider.LastSystemPrompt);
            Assert.DoesNotContain("hair", provider.LastSystemPrompt, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task SearchAsync_ConfiguredStoreSettings_PromptUsesConfiguredDescription()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            await new StoreSettingsService(dbContext).UpdateAsync(new UpdateStoreSettingsRequest(
                "Crumb & Co", "Fresh today", "Bread worth the wait.", "Baked every morning.",
                "Search our breads", "an artisan bakery"));
            var provider = new FakeAiProvider(EmptyCriteria);
            var sut = new AiSearchService(provider, new ProductService(dbContext), new StoreSettingsService(dbContext));

            await sut.SearchAsync("anything", CancellationToken.None);

            Assert.Contains("an artisan bakery", provider.LastSystemPrompt);
        }

        [Fact]
        public async Task SearchAsync_ValidCriteria_ReturnsMatchingProducts()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var product = await SeedProductAsync(dbContext, "Bundles");

            var provider = new FakeAiProvider(
                """{"category":"Bundles","colour":null,"texture":null,"minLength":null,"maxLength":null,"maxPrice":null}""");
            var sut = new AiSearchService(provider, new ProductService(dbContext), new StoreSettingsService(dbContext));

            var result = await sut.SearchAsync("affordable bundles", CancellationToken.None);

            var dto = Assert.Single(result.Products);
            Assert.Equal(product.Id, dto.Id);
            Assert.Equal("Bundles", result.InterpretedCriteria.Category);
        }

        [Fact]
        public async Task SearchAsync_EmptyCriteria_ReturnsAllActiveProducts()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            await SeedProductAsync(dbContext, "Bundles");
            await SeedProductAsync(dbContext, "Wigs");

            var provider = new FakeAiProvider(
                """{"category":null,"colour":null,"texture":null,"minLength":null,"maxLength":null,"maxPrice":null}""");
            var sut = new AiSearchService(provider, new ProductService(dbContext), new StoreSettingsService(dbContext));

            var result = await sut.SearchAsync("hello", CancellationToken.None);

            Assert.Equal(2, result.Products.Count);
        }

        [Fact]
        public async Task SearchAsync_MaxPriceCriteria_FiltersOnBasePrice()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var cheap = await SeedProductAsync(dbContext, "Bundles");
            cheap.BasePrice = 900m;
            var expensive = await SeedProductAsync(dbContext, "Wigs");
            expensive.BasePrice = 5000m;
            await dbContext.SaveChangesAsync();

            var provider = new FakeAiProvider(
                """{"category":null,"colour":null,"texture":null,"minLength":null,"maxLength":null,"maxPrice":2000}""");
            var sut = new AiSearchService(provider, new ProductService(dbContext), new StoreSettingsService(dbContext));

            var result = await sut.SearchAsync("affordable products under R2000", CancellationToken.None);

            var dto = Assert.Single(result.Products);
            Assert.Equal(cheap.Id, dto.Id);
        }

        [Fact]
        public async Task SearchAsync_Throws_WhenProviderFails()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var sut = new AiSearchService(new ThrowingAiProvider(), new ProductService(dbContext), new StoreSettingsService(dbContext));

            await Assert.ThrowsAsync<AiSearchUnavailableException>(() => sut.SearchAsync("anything", CancellationToken.None));
        }

        [Fact]
        public async Task SearchAsync_Throws_WhenOutputIsMalformedJson()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var provider = new FakeAiProvider("not valid json");
            var sut = new AiSearchService(provider, new ProductService(dbContext), new StoreSettingsService(dbContext));

            await Assert.ThrowsAsync<AiSearchUnavailableException>(() => sut.SearchAsync("anything", CancellationToken.None));
        }

        [Fact]
        public async Task SearchAsync_Throws_WhenLengthIsNegative()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var provider = new FakeAiProvider(
                """{"category":null,"colour":null,"texture":null,"minLength":-5,"maxLength":null,"maxPrice":null}""");
            var sut = new AiSearchService(provider, new ProductService(dbContext), new StoreSettingsService(dbContext));

            await Assert.ThrowsAsync<AiSearchUnavailableException>(() => sut.SearchAsync("anything", CancellationToken.None));
        }

        [Fact]
        public async Task SearchAsync_Throws_WhenMinLengthExceedsMaxLength()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var provider = new FakeAiProvider(
                """{"category":null,"colour":null,"texture":null,"minLength":20,"maxLength":10,"maxPrice":null}""");
            var sut = new AiSearchService(provider, new ProductService(dbContext), new StoreSettingsService(dbContext));

            await Assert.ThrowsAsync<AiSearchUnavailableException>(() => sut.SearchAsync("anything", CancellationToken.None));
        }
    }
}
