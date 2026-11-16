using System;
using System.Collections.Generic;
using System.Linq;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Settings;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Settings
{
    public class StoreSettingsServiceTests
    {
        private static IAppDbContext CreateContext() =>
            new TestDbContext(new DbContextOptionsBuilder<TestDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options);

        private static UpdateStoreSettingsRequest ValidRequest(string storeName = "Crumb & Co") => new(
            storeName, "Fresh today", "Bread worth the wait.", "Baked every morning.",
            "Search our breads", "an artisan bakery");

        [Fact]
        public async Task GetAsync_NoRow_ReturnsGenericDefaults()
        {
            var sut = new StoreSettingsService(CreateContext());

            var result = await sut.GetAsync();

            Assert.Equal(StoreSettingsService.Defaults, result);
            Assert.DoesNotContain("hair", result.HeroHeadline + result.HeroSubtext + result.SearchPlaceholder + result.BusinessDescription,
                StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task UpdateAsync_FirstCall_CreatesRow_SecondCall_UpdatesSameRow()
        {
            var dbContext = CreateContext();
            var sut = new StoreSettingsService(dbContext);

            await sut.UpdateAsync(ValidRequest("First Name"));
            await sut.UpdateAsync(ValidRequest("Second Name"));

            Assert.Equal(1, await dbContext.StoreSettings.CountAsync());
            Assert.Equal("Second Name", (await sut.GetAsync()).StoreName);
        }

        [Fact]
        public async Task UpdateAsync_TrimsValues()
        {
            var sut = new StoreSettingsService(CreateContext());

            var result = await sut.UpdateAsync(ValidRequest("  Crumb & Co  "));

            Assert.Equal("Crumb & Co", result.StoreName);
        }

        [Fact]
        public async Task UpdateAsync_BlankField_Throws()
        {
            var sut = new StoreSettingsService(CreateContext());

            await Assert.ThrowsAsync<ValidationException>(() => sut.UpdateAsync(ValidRequest("   ")));
        }

        [Fact]
        public async Task UpdateAsync_TooLongField_Throws()
        {
            var sut = new StoreSettingsService(CreateContext());

            await Assert.ThrowsAsync<ValidationException>(() => sut.UpdateAsync(ValidRequest(new string('x', 101))));
        }
            [Fact]
        public async Task GetAsync_NoLayoutChosen_ReturnsTheOriginalHomepage()
        {
            var sut = new StoreSettingsService(CreateContext());
            Assert.Equal(["hero", "categories", "featured"], (await sut.GetAsync()).HomepageSections);

            // A store that saved its text settings but never chose a layout keeps the original homepage too.
            await sut.UpdateAsync(ValidRequest());
            var result = await sut.GetAsync();
            Assert.Equal(["hero", "categories", "featured"], result.HomepageSections);
            Assert.Null(result.SpotlightProductId);
        }

        [Fact]
        public async Task UpdateHomepageAsync_SavesSectionsInOrder_AndTheSpotlightProduct()
        {
            var dbContext = CreateContext();
            var productId = await AddProductAsync(dbContext);
            var sut = new StoreSettingsService(dbContext);

            await sut.UpdateHomepageAsync(new UpdateHomepageRequest([" Hero", "VIDEOS", "spotlight", "shelves"], productId));

            var result = await sut.GetAsync();
            Assert.Equal(["hero", "videos", "spotlight", "shelves"], result.HomepageSections);
            Assert.Equal(productId, result.SpotlightProductId);
            // No settings row existed, so the text settings start from the defaults.
            Assert.Equal(StoreSettingsService.Defaults.StoreName, result.StoreName);
        }

        [Fact]
        public async Task TextAndLayoutUpdates_DontOverwriteEachOther()
        {
            var sut = new StoreSettingsService(CreateContext());

            await sut.UpdateAsync(ValidRequest("Before"));
            await sut.UpdateHomepageAsync(new UpdateHomepageRequest(["videos", "hero"], null));
            await sut.UpdateAsync(ValidRequest("After"));

            var result = await sut.GetAsync();
            Assert.Equal("After", result.StoreName);
            Assert.Equal(["videos", "hero"], result.HomepageSections);
        }

        public static IEnumerable<object?[]> InvalidSections()
        {
            yield return [null];
            yield return [new List<string>()];
            yield return [new List<string> { "hero", "dj-stuff" }];
            yield return [new List<string> { "hero", "videos", "hero" }];
        }

        [Theory]
        [MemberData(nameof(InvalidSections))]
        public async Task UpdateHomepageAsync_InvalidSections_AreRejected_AndNothingChanges(List<string>? sections)
        {
            var sut = new StoreSettingsService(CreateContext());
            await sut.UpdateHomepageAsync(new UpdateHomepageRequest(["videos", "hero"], null));

            await Assert.ThrowsAsync<ValidationException>(() => sut.UpdateHomepageAsync(new UpdateHomepageRequest(sections, null)));

            Assert.Equal(["videos", "hero"], (await sut.GetAsync()).HomepageSections);
        }

        [Fact]
        public async Task UpdateHomepageAsync_UnknownSpotlightProduct_IsRejected()
        {
            var sut = new StoreSettingsService(CreateContext());

            var ex = await Assert.ThrowsAsync<ValidationException>(() =>
                sut.UpdateHomepageAsync(new UpdateHomepageRequest(["hero", "spotlight"], Guid.NewGuid())));

            Assert.Contains("spotlight", ex.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task UpdateHomepageAsync_SavesTheHeroProduct_AndLeavingItOutClearsIt()
        {
            var dbContext = CreateContext();
            var productId = await AddProductAsync(dbContext);
            var sut = new StoreSettingsService(dbContext);

            await sut.UpdateHomepageAsync(new UpdateHomepageRequest(["hero", "shelves"], null, productId));
            Assert.Equal(productId, (await sut.GetAsync()).HeroProductId);

            // The layout is saved as a whole: a request without a hero product goes back to the automatic choice.
            await sut.UpdateHomepageAsync(new UpdateHomepageRequest(["hero", "shelves"], null));
            Assert.Null((await sut.GetAsync()).HeroProductId);
        }

        [Fact]
        public async Task UpdateHomepageAsync_UnknownHeroProduct_IsRejected_AndNothingChanges()
        {
            var sut = new StoreSettingsService(CreateContext());
            await sut.UpdateHomepageAsync(new UpdateHomepageRequest(["videos", "hero"], null));

            var ex = await Assert.ThrowsAsync<ValidationException>(() =>
                sut.UpdateHomepageAsync(new UpdateHomepageRequest(["hero"], null, Guid.NewGuid())));

            Assert.Contains("hero", ex.Message, StringComparison.OrdinalIgnoreCase);
            var result = await sut.GetAsync();
            Assert.Equal(["videos", "hero"], result.HomepageSections);
            Assert.Null(result.HeroProductId);
        }

        private static async Task<Guid> AddProductAsync(IAppDbContext dbContext)
        {
            var category = new Category { Id = Guid.NewGuid(), Name = "Tickets", IsActive = true };
            var product = new Product { Id = Guid.NewGuid(), Name = "VIP", CategoryId = category.Id, BasePrice = 450m };
            dbContext.Categories.Add(category);
            dbContext.Products.Add(product);
            await dbContext.SaveChangesAsync();
            return product.Id;
        }
    }
}
