using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Ai;
using SilvanoCommerce.Application.Products;
using SilvanoCommerce.Application.Settings;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Ai
{
    public class AiRecommendationCacheTests
    {
        private class CountingAiProvider(Func<string> respond) : IAiProvider
        {
            public int Calls { get; private set; }

            public Task<string> GenerateStructuredOutputAsync(
                string systemPrompt, string userMessage, string jsonSchema, CancellationToken cancellationToken = default)
            {
                Calls++;
                return Task.FromResult(respond());
            }

            public Task<string> RunToolConversationAsync(
                string systemPrompt, string userMessage, List<AiToolDefinition> tools,
                Func<string, string, CancellationToken, Task<string>> executeToolAsync, CancellationToken cancellationToken = default)
                => throw new NotImplementedException();
        }

        private class DictionaryCache : IRecommendationCache
        {
            public Dictionary<Guid, IReadOnlyList<Guid>> Entries { get; } = [];

            public bool TryGet(Guid productId, out IReadOnlyList<Guid> recommendedProductIds)
            {
                var found = Entries.TryGetValue(productId, out var ids);
                recommendedProductIds = ids ?? [];
                return found;
            }

            public void Set(Guid productId, IReadOnlyList<Guid> recommendedProductIds) => Entries[productId] = recommendedProductIds;
        }

        private readonly IAppDbContext _db = new TestDbContext(new DbContextOptionsBuilder<TestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        private readonly DictionaryCache _cache = new();

        private AiRecommendationService Sut(IAiProvider provider) =>
            new(provider, new ProductService(_db), new StoreSettingsService(_db), _cache);

        private async Task<Product> SeedProductAsync(string name, decimal price = 1200m)
        {
            var category = new Category { Id = Guid.NewGuid(), Name = $"{name} category", IsActive = true };
            var product = new Product { Id = Guid.NewGuid(), Name = name, Category = category, CategoryId = category.Id, BasePrice = price, IsActive = true };
            var variant = new ProductVariant { Id = Guid.NewGuid(), Product = product, ProductId = product.Id, Sku = $"{name}-SKU", Price = price, IsActive = true };
            _db.Categories.Add(category);
            _db.Products.Add(product);
            _db.ProductVariants.Add(variant);
            _db.Inventories.Add(new Inventory { Id = Guid.NewGuid(), ProductVariant = variant, ProductVariantId = variant.Id, Quantity = 10 });
            await _db.SaveChangesAsync();
            return product;
        }

        [Fact]
        public async Task SecondViewOfTheSameProduct_UsesTheCache_WithoutCallingTheAi()
        {
            var source = await SeedProductAsync("Sourdough");
            var other = await SeedProductAsync("Rye");
            var provider = new CountingAiProvider(() => $$"""{"productIds":["{{other.Id}}"]}""");

            var first = await Sut(provider).RecommendAsync(source.Id);
            var second = await Sut(provider).RecommendAsync(source.Id);

            Assert.Equal(1, provider.Calls);
            Assert.Equal([other.Id], first.Select(p => p.Id));
            Assert.Equal([other.Id], second.Select(p => p.Id));
        }

        [Fact]
        public async Task CachedRecommendations_ShowCurrentPrices_AndDropDeactivatedProducts()
        {
            var source = await SeedProductAsync("Sourdough");
            var kept = await SeedProductAsync("Rye", price: 50m);
            var removed = await SeedProductAsync("Brioche");
            var provider = new CountingAiProvider(() => $$"""{"productIds":["{{kept.Id}}","{{removed.Id}}"]}""");
            await Sut(provider).RecommendAsync(source.Id);

            kept.BasePrice = 65m;
            removed.IsActive = false;
            await _db.SaveChangesAsync();
            var result = await Sut(provider).RecommendAsync(source.Id);

            Assert.Equal(1, provider.Calls);
            var only = Assert.Single(result);
            Assert.Equal(kept.Id, only.Id);
            Assert.Equal(65m, only.BasePrice);
        }

        [Fact]
        public async Task OnlyRealCandidates_AreCached()
        {
            var source = await SeedProductAsync("Sourdough");
            var real = await SeedProductAsync("Rye");
            var provider = new CountingAiProvider(() => $$"""{"productIds":["{{Guid.NewGuid()}}","{{real.Id}}"]}""");

            await Sut(provider).RecommendAsync(source.Id);

            Assert.Equal([real.Id], _cache.Entries[source.Id]);
        }

        [Fact]
        public async Task AFailedAiCall_IsNotCached()
        {
            var source = await SeedProductAsync("Sourdough");
            await SeedProductAsync("Rye");
            var provider = new CountingAiProvider(() => "not json");

            await Assert.ThrowsAsync<AiRecommendationUnavailableException>(() => Sut(provider).RecommendAsync(source.Id));

            Assert.Empty(_cache.Entries);
        }
    }
}
