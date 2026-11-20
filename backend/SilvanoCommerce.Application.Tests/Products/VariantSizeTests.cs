using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Ai;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Application.Products;
using SilvanoCommerce.Application.Settings;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Products
{
    /// <summary>Variants can carry a size (clothing, shoes...), alongside length/colour/texture.</summary>
    public class VariantSizeTests
    {
        private readonly IAppDbContext _db = new TestDbContext(new DbContextOptionsBuilder<TestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

        private async Task<Product> SeedDressAsync()
        {
            var category = new Category { Id = Guid.NewGuid(), Name = "Dresses", IsActive = true };
            var dress = new Product { Id = Guid.NewGuid(), Name = "Linen Wrap Dress", Category = category, CategoryId = category.Id, BasePrice = 899m, IsActive = true };
            _db.Categories.Add(category);
            _db.Products.Add(dress);
            AddVariant(dress, "DRESS-BLK-M", "Black", "M");
            AddVariant(dress, "DRESS-SND-L", "Sand", "L");
            await _db.SaveChangesAsync();
            return dress;
        }

        private void AddVariant(Product product, string sku, string colour, string size)
        {
            var variant = new ProductVariant { Id = Guid.NewGuid(), Product = product, ProductId = product.Id, Sku = sku, Colour = colour, Size = size, Price = product.BasePrice, IsActive = true };
            _db.ProductVariants.Add(variant);
            _db.Inventories.Add(new Inventory { Id = Guid.NewGuid(), ProductVariant = variant, ProductVariantId = variant.Id, Quantity = 5 });
        }

        [Fact]
        public async Task CreateAndUpdate_KeepTheSize()
        {
            var dress = await SeedDressAsync();
            var service = new ProductVariantService(_db);

            var created = await service.CreateVariantAsync(dress.Id, new CreateVariantRequest("DRESS-BLK-S", null, "Black", null, 899m, Size: "S"));
            Assert.Equal("S", created.Size);

            var updated = await service.UpdateVariantAsync(dress.Id, created.Id, new UpdateVariantRequest("DRESS-BLK-S", null, "Black", null, 899m, Size: "XS"));
            Assert.Equal("XS", updated!.Size);
            Assert.Equal("XS", (await new ProductService(_db).GetProductByIdAsync(dress.Id))!.Variants.Single(v => v.Sku == "DRESS-BLK-S").Size);
        }

        [Fact]
        public async Task Filter_BySize_IsCaseInsensitive()
        {
            await SeedDressAsync();
            var products = new ProductService(_db);

            Assert.Single(await products.GetAllProductsAsync(new ProductFilter(Size: "m"), CancellationToken.None));
            Assert.Empty(await products.GetAllProductsAsync(new ProductFilter(Size: "XL"), CancellationToken.None));
        }

        [Fact]
        public async Task Filter_SizeAndColour_MustMatchTheSameVariant()
        {
            // Black comes in M and sand in L: there's no black L, so this finds nothing.
            await SeedDressAsync();
            var products = new ProductService(_db);

            Assert.Empty(await products.GetAllProductsAsync(new ProductFilter(Colour: "Black", Size: "L"), CancellationToken.None));
            Assert.Single(await products.GetAllProductsAsync(new ProductFilter(Colour: "Black", Size: "M"), CancellationToken.None));
        }

        [Fact]
        public async Task OrderLines_LabelTheSizeLast()
        {
            var dress = await SeedDressAsync();
            var variant = await _db.ProductVariants.SingleAsync(v => v.Sku == "DRESS-BLK-M");

            var order = await new OrderService(_db).CreateOrderAsync(
                new CreateOrderRequest("Thandi", "thandi@example.com", [new CreateOrderItemRequest(variant.Id, 1)], "082 123 4567"));

            Assert.Equal("Black / M", Assert.Single(order.Items).SelectedVariation);
        }

        private class SizeOnlyAiProvider : IAiProvider
        {
            public Task<string> GenerateStructuredOutputAsync(
                string systemPrompt, string userMessage, string jsonSchema, CancellationToken cancellationToken = default)
                => Task.FromResult("""{"category":null,"colour":null,"texture":null,"size":"L","minLength":null,"maxLength":null,"maxPrice":null}""");

            public Task<string> RunToolConversationAsync(
                string systemPrompt, string userMessage, List<AiToolDefinition> tools,
                Func<string, string, CancellationToken, Task<string>> executeToolAsync, CancellationToken cancellationToken = default)
                => throw new NotImplementedException();
        }

        [Fact]
        public async Task AiSearch_PassesTheSizeToTheRealFilter()
        {
            await SeedDressAsync();
            var sut = new AiSearchService(new SizeOnlyAiProvider(), new ProductService(_db), new StoreSettingsService(_db));

            var result = await sut.SearchAsync("a dress in large");

            Assert.Equal("L", result.InterpretedCriteria.Size);
            Assert.Single(result.Products);
        }
    }
}
