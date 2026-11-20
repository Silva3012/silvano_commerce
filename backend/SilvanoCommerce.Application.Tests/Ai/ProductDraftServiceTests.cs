using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Ai;
using SilvanoCommerce.Application.Settings;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Ai
{
    /// <summary>
    /// The listing assistant's rules, checked with a scripted provider (no live AI): only the store's own categories,
    /// near-duplicates matched, price only from the notes, no unprovable claims, code-made SKUs, the photo passed on.
    /// </summary>
    public class ProductDraftServiceTests
    {
        /// <summary>Returns a scripted draft and records what it was sent.</summary>
        private class ScriptedProvider(object draft) : IAiProvider
        {
            public string? System { get; private set; }
            public string? UserMessage { get; private set; }
            public AiImage? Image { get; private set; }
            public int Calls { get; private set; }

            public Task<string> GenerateStructuredOutputAsync(string systemPrompt, string userMessage, string jsonSchema, CancellationToken cancellationToken = default) =>
                GenerateStructuredOutputAsync(systemPrompt, userMessage, jsonSchema, null, cancellationToken);

            public Task<string> GenerateStructuredOutputAsync(string systemPrompt, string userMessage, string jsonSchema, AiImage? image, CancellationToken cancellationToken = default)
            {
                Calls++;
                (System, UserMessage, Image) = (systemPrompt, userMessage, image);
                return Task.FromResult(draft is string s ? s : JsonSerializer.Serialize(draft));
            }

            public Task<string> RunToolConversationAsync(string systemPrompt, string userMessage, System.Collections.Generic.List<AiToolDefinition> tools,
                Func<string, string, CancellationToken, Task<string>> executeToolAsync, CancellationToken cancellationToken = default) =>
                throw new NotSupportedException();
        }

        private static readonly Guid Dresses = Guid.NewGuid();
        private static readonly Guid Tops = Guid.NewGuid();
        private static readonly Guid Retired = Guid.NewGuid();
        private static readonly AiImage Photo = new([0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3], "image/jpeg");

        private static async Task<TestDbContext> SeedAsync()
        {
            var db = new TestDbContext(new DbContextOptionsBuilder<TestDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
            var dresses = new Category { Id = Dresses, Name = "Dresses", IsActive = true };
            var product = new Product { Id = Guid.NewGuid(), Name = "Linen Wrap Dress", Category = dresses, CategoryId = Dresses, BasePrice = 899m, IsActive = true };
            db.AddRange(
                dresses,
                new Category { Id = Tops, Name = "Tops", IsActive = true },
                new Category { Id = Retired, Name = "Old Stock", IsActive = false },
                product,
                new ProductVariant { Id = Guid.NewGuid(), Product = product, ProductId = product.Id, Sku = "BSD-SAND-M", Colour = "Sand", Size = "M", Price = 899m, IsActive = true },
                new StoreSettings { Id = Guid.NewGuid(), StoreName = "Crumb & Co", BusinessDescription = "a small fashion boutique" });
            await db.SaveChangesAsync();
            return db;
        }

        private static object Draft(
            string name = "Beaded Sun Dress", string description = "A light dress with beaded straps. It ties at the waist.",
            string? categoryId = null, string? newCategoryName = null, decimal? price = null, object[]? variants = null) => new
        {
            name, description, categoryId, newCategoryName, price,
            variants = variants ?? new object[] { new { colour = "Sand", texture = (string?)null, size = "M", length = (string?)null } },
        };

        private static ProductDraftService Service(TestDbContext db, IAiProvider ai) => new(db, ai, new StoreSettingsService(db));

        [Fact]
        public async Task TheDraft_KeepsAStoreCategory_AndThePromptHasTheStoresOwnCategoriesAndValues()
        {
            var db = await SeedAsync();
            var ai = new ScriptedProvider(Draft(categoryId: Dresses.ToString()));

            var draft = await Service(db, ai).DraftAsync(new ProductDraftRequest("Beaded sun dress, sizes S and M", null));

            Assert.Equal(Dresses, draft.CategoryId);
            Assert.Null(draft.SuggestedCategoryName);
            Assert.Contains(Dresses.ToString(), ai.System);
            Assert.Contains("\"Tops\"", ai.System);
            Assert.DoesNotContain("Old Stock", ai.System); // inactive categories aren't offered
            Assert.Contains("Sand", ai.System);
            Assert.Contains("a small fashion boutique", ai.System);
            Assert.Contains("Beaded sun dress, sizes S and M", ai.UserMessage);
        }

        [Fact]
        public async Task AMadeUpCategoryId_IsDropped_AndANewNameBecomesASuggestion()
        {
            var db = await SeedAsync();
            var ai = new ScriptedProvider(Draft(categoryId: Guid.NewGuid().ToString(), newCategoryName: "  Beach   Wear "));

            var draft = await Service(db, ai).DraftAsync(new ProductDraftRequest("A beach cover-up", null));

            Assert.Null(draft.CategoryId);
            Assert.Equal("Beach Wear", draft.SuggestedCategoryName);
            Assert.Contains(draft.Warnings, w => w.Contains("isn't one of yours"));
        }

        [Fact]
        public async Task AnInactiveCategoryId_IsDropped()
        {
            var db = await SeedAsync();

            var draft = await Service(db, new ScriptedProvider(Draft(categoryId: Retired.ToString()))).DraftAsync(new ProductDraftRequest("x", null));

            Assert.Null(draft.CategoryId);
        }

        [Theory]
        [InlineData("dress")]
        [InlineData("DRESSES")]
        [InlineData("Dreses")]
        [InlineData("dresses ")]
        public async Task ANearlySameNewCategory_UsesTheExistingOne(string suggested)
        {
            var db = await SeedAsync();

            var draft = await Service(db, new ScriptedProvider(Draft(newCategoryName: suggested))).DraftAsync(new ProductDraftRequest("x", null));

            Assert.Equal(Dresses, draft.CategoryId);
            Assert.Null(draft.SuggestedCategoryName);
            Assert.Contains(draft.Warnings, w => w.Contains("existing category \"Dresses\""));
        }

        [Theory]
        [InlineData("Sells for R450", 450)]
        [InlineData("price 450", 450)]
        [InlineData("R 1 299.00 each", 1299)]
        [InlineData("R1,299", 1299)]
        [InlineData("only R450,50", 450.5)]
        public async Task APriceInTheNotes_IsKept(string notes, double price)
        {
            var db = await SeedAsync();

            var draft = await Service(db, new ScriptedProvider(Draft(price: (decimal)price))).DraftAsync(new ProductDraftRequest(notes, null));

            Assert.Equal((decimal)price, draft.Price);
        }

        [Fact]
        public async Task APriceNotInTheNotes_IsRemoved()
        {
            var db = await SeedAsync();

            var draft = await Service(db, new ScriptedProvider(Draft(price: 899m))).DraftAsync(new ProductDraftRequest("Beaded sun dress, R450", null));

            Assert.Null(draft.Price);
            Assert.Contains(draft.Warnings, w => w.StartsWith("Price left out"));
        }

        [Fact]
        public async Task APhotoOnlyDraft_NeverHasAPrice_AndThePhotoReachesTheProviderUntouched()
        {
            var db = await SeedAsync();
            var ai = new ScriptedProvider(Draft(price: 450m));

            var draft = await Service(db, ai).DraftAsync(new ProductDraftRequest(null, Photo));

            Assert.Null(draft.Price);
            Assert.Same(Photo, ai.Image);
            Assert.Equal("image/jpeg", ai.Image!.MediaType);
            Assert.Equal(Photo.Data, ai.Image.Data);
            Assert.Contains("no notes", ai.UserMessage);
        }

        [Fact]
        public async Task AClaimTheNotesDidNotMake_IsRemovedWithAWarning()
        {
            var db = await SeedAsync();
            var ai = new ScriptedProvider(Draft(description: "A flowing sun dress. Made from 100% silk! It ties at the waist."));

            var draft = await Service(db, ai).DraftAsync(new ProductDraftRequest("Sun dress, ties at the waist", Photo));

            Assert.Equal("A flowing sun dress. It ties at the waist.", draft.Description);
            Assert.Contains(draft.Warnings, w => w.Contains("\"100%\""));
        }

        [Fact]
        public async Task AClaimTheNotesMade_IsKept()
        {
            var db = await SeedAsync();
            var ai = new ScriptedProvider(Draft(description: "A pure silk dress. Hand wash only."));

            var draft = await Service(db, ai).DraftAsync(new ProductDraftRequest("Silk dress, hand wash", null));

            Assert.Equal("A pure silk dress. Hand wash only.", draft.Description);
            Assert.Empty(draft.Warnings);
        }

        [Fact]
        public async Task Variants_AreTidiedDeduplicatedAndGetUniqueSkusMadeInCode()
        {
            var db = await SeedAsync();
            var ai = new ScriptedProvider(Draft(variants: new object[]
            {
                new { colour = "Sand", texture = (string?)null, size = "M", length = (string?)null },
                new { colour = " sand ", texture = (string?)null, size = "m", length = (string?)null }, // the same one again
                new { colour = "Sand", texture = (string?)null, size = "L", length = (string?)null },
            }));

            var draft = await Service(db, ai).DraftAsync(new ProductDraftRequest("Beaded sun dress in sand, M and L", null));

            Assert.Equal(2, draft.Variants.Count);
            // Initials of the name, then up to 3 letters of the colour and the size (a clash gets a suffix: next test).
            Assert.Equal("BSD-SAN-M", draft.Variants[0].Sku);
            Assert.Equal("BSD-SAN-L", draft.Variants[1].Sku);
            Assert.All(draft.Variants, v => Assert.True(v.Sku.Length <= 50));
            Assert.Equal(draft.Variants.Count, draft.Variants.Select(v => v.Sku).Distinct().Count());
        }

        [Fact]
        public async Task ASkuAlreadyInTheStore_GetsASuffix()
        {
            var db = await SeedAsync();
            db.ProductVariants.Add(new ProductVariant { Id = Guid.NewGuid(), ProductId = (await db.Products.FirstAsync()).Id, Sku = "BSD-SAN-M", Price = 1m, IsActive = true });
            await db.SaveChangesAsync();

            var draft = await Service(db, new ScriptedProvider(Draft())).DraftAsync(new ProductDraftRequest("x", null));

            Assert.Equal("BSD-SAN-M-2", Assert.Single(draft.Variants).Sku);
        }

        [Fact]
        public async Task NoVariants_StillGivesOneToSell_AndMoreThanTwentyAreCut()
        {
            var db = await SeedAsync();
            var none = await Service(db, new ScriptedProvider(Draft(variants: Array.Empty<object>()))).DraftAsync(new ProductDraftRequest("x", null));
            var many = await Service(db, new ScriptedProvider(Draft(variants: Enumerable.Range(1, 25)
                .Select(i => (object)new { colour = (string?)null, texture = (string?)null, size = i.ToString(), length = (string?)null }).ToArray())))
                .DraftAsync(new ProductDraftRequest("x", null));

            Assert.Equal("BSD", Assert.Single(none.Variants).Sku);
            Assert.Equal(20, many.Variants.Count);
            Assert.Contains(many.Warnings, w => w.Contains("first 20"));
        }

        [Theory]
        [InlineData(null, false, "Add some notes")]
        [InlineData("   ", false, "Add some notes")]
        public async Task EmptyInput_IsRefused(string? notes, bool withImage, string message)
        {
            var db = await SeedAsync();
            var ai = new ScriptedProvider(Draft());

            var ex = await Assert.ThrowsAsync<ValidationException>(() => Service(db, ai).DraftAsync(new ProductDraftRequest(notes, withImage ? Photo : null)));

            Assert.StartsWith(message, ex.Message);
            Assert.Equal(0, ai.Calls);
        }

        [Fact]
        public async Task TooLongNotes_AWrongPhotoTypeOrAnOversizedPhoto_AreRefusedBeforeCallingTheAi()
        {
            var db = await SeedAsync();
            var ai = new ScriptedProvider(Draft());

            await Assert.ThrowsAsync<ValidationException>(() => Service(db, ai).DraftAsync(new ProductDraftRequest(new string('x', 2001), null)));
            await Assert.ThrowsAsync<ValidationException>(() => Service(db, ai).DraftAsync(new ProductDraftRequest(null, new AiImage([1, 2], "image/gif"))));
            await Assert.ThrowsAsync<ValidationException>(() => Service(db, ai).DraftAsync(new ProductDraftRequest(null, new AiImage(new byte[ProductDraftService.MaxImageBytes + 1], "image/png"))));

            Assert.Equal(0, ai.Calls);
        }

        [Theory]
        [InlineData("not json at all")]
        [InlineData("{\"name\": \"\", \"description\": \"x\", \"categoryId\": null, \"newCategoryName\": null, \"price\": null, \"variants\": []}")]
        public async Task ABrokenAiReply_MeansTheAssistantIsUnavailable(string reply)
        {
            var db = await SeedAsync();

            await Assert.ThrowsAsync<AiProductDraftUnavailableException>(
                () => Service(db, new ScriptedProvider(reply)).DraftAsync(new ProductDraftRequest("x", null)));
        }
    }
}
