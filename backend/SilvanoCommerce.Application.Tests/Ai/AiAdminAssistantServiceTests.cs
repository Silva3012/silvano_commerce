using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Ai;
using SilvanoCommerce.Application.Inventories;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Application.Products;
using SilvanoCommerce.Application.Settings;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Ai
{
    public class AiAdminAssistantServiceTests
    {
        /// <summary>
        /// Drives the real executeToolAsync callback itself with a scripted sequence of
        /// (toolName, inputJson) requests, exactly like AnthropicAiProvider would when the
        /// model requests tools - without any network call.
        /// </summary>
        private class ScriptedToolCallingProvider(List<(string Name, string InputJson)> toolCalls, string finalAnswer) : IAiProvider
        {
            public List<string> ToolResults { get; } = [];

            public Task<string> GenerateStructuredOutputAsync(
                string systemPrompt, string userMessage, string jsonSchema, CancellationToken cancellationToken = default)
                => throw new NotImplementedException();

            public async Task<string> RunToolConversationAsync(
                string systemPrompt, string userMessage, List<AiToolDefinition> tools,
                Func<string, string, CancellationToken, Task<string>> executeToolAsync, CancellationToken cancellationToken = default)
            {
                foreach (var (name, inputJson) in toolCalls)
                {
                    ToolResults.Add(await executeToolAsync(name, inputJson, cancellationToken));
                }
                return finalAnswer;
            }
        }

        private class ThrowingAiProvider : IAiProvider
        {
            public Task<string> GenerateStructuredOutputAsync(
                string systemPrompt, string userMessage, string jsonSchema, CancellationToken cancellationToken = default)
                => throw new NotImplementedException();

            public Task<string> RunToolConversationAsync(
                string systemPrompt, string userMessage, List<AiToolDefinition> tools,
                Func<string, string, CancellationToken, Task<string>> executeToolAsync, CancellationToken cancellationToken = default)
                => throw new InvalidOperationException("simulated provider failure");
        }

        private static IAppDbContext CreateContext(string dbName)
        {
            var options = new DbContextOptionsBuilder<TestDbContext>()
                .UseInMemoryDatabase(databaseName: dbName)
                .Options;

            return new TestDbContext(options);
        }

        private static AiAdminAssistantService CreateSut(IAppDbContext dbContext, IAiProvider provider)
        {
            return new AiAdminAssistantService(
                provider,
                new ProductService(dbContext),
                new InventoryService(dbContext),
                new OrderService(dbContext),
                new StoreSettingsService(dbContext),
                NullLogger<AiAdminAssistantService>.Instance);
        }

        private static async Task<ProductVariant> SeedLowStockVariantAsync(IAppDbContext dbContext)
        {
            var category = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };
            var product = new Product { Id = Guid.NewGuid(), Name = "Straight Bundle", Category = category, CategoryId = category.Id, BasePrice = 1200m, IsActive = true };
            var variant = new ProductVariant { Id = Guid.NewGuid(), Product = product, ProductId = product.Id, Sku = "SB-14", Price = 1200m, IsActive = true };
            var inventory = new Inventory { Id = Guid.NewGuid(), ProductVariant = variant, ProductVariantId = variant.Id, Quantity = 2 };

            dbContext.Categories.Add(category);
            dbContext.Products.Add(product);
            dbContext.ProductVariants.Add(variant);
            dbContext.Inventories.Add(inventory);
            await dbContext.SaveChangesAsync();

            return variant;
        }

        [Fact]
        public async Task AskAsync_GetLowStockProducts_ReturnsRealInventoryAndRecordsToolCall()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var variant = await SeedLowStockVariantAsync(dbContext);

            var provider = new ScriptedToolCallingProvider(
                [("get_low_stock_products", "{}")],
                "You have 1 low-stock item.");
            var sut = CreateSut(dbContext, provider);

            var result = await sut.AskAsync("Which products are low in stock?", CancellationToken.None);

            Assert.Equal("You have 1 low-stock item.", result.Answer);
            Assert.Equal(["get_low_stock_products"], result.ToolCalls);
            Assert.Contains(variant.Sku, provider.ToolResults[0]);
        }

        [Fact]
        public async Task AskAsync_UnregisteredToolName_NeverExecutesAndReturnsErrorResult()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());

            var provider = new ScriptedToolCallingProvider(
                [("delete_all_products", "{}")],
                "I can't do that.");
            var sut = CreateSut(dbContext, provider);

            var result = await sut.AskAsync("Delete everything.", CancellationToken.None);

            Assert.Empty(result.ToolCalls);
            Assert.Contains("not available", provider.ToolResults[0]);
        }

        [Fact]
        public async Task AskAsync_GetProductWithUnknownId_ReturnsErrorWithoutThrowing()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var missingId = Guid.NewGuid();

            var provider = new ScriptedToolCallingProvider(
                [("get_product", $$"""{"productId":"{{missingId}}"}""")],
                "I couldn't find that product.");
            var sut = CreateSut(dbContext, provider);

            var result = await sut.AskAsync("Tell me about this product.", CancellationToken.None);

            Assert.Equal(["get_product"], result.ToolCalls);
            Assert.Contains("No product found", provider.ToolResults[0]);
        }

        [Fact]
        public async Task AskAsync_GetOrderWithMalformedId_ReturnsErrorWithoutThrowing()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());

            var provider = new ScriptedToolCallingProvider(
                [("get_order", """{"orderId":"not-a-guid"}""")],
                "I couldn't find that order.");
            var sut = CreateSut(dbContext, provider);

            var result = await sut.AskAsync("How is order not-a-guid doing?", CancellationToken.None);

            Assert.Equal(["get_order"], result.ToolCalls);
            Assert.Contains("valid orderId", provider.ToolResults[0]);
        }

        [Fact]
        public async Task AskAsync_Throws_WhenProviderFails()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var sut = CreateSut(dbContext, new ThrowingAiProvider());

            await Assert.ThrowsAsync<AiAdminAssistantUnavailableException>(
                () => sut.AskAsync("anything", CancellationToken.None));
        }
    }
}
