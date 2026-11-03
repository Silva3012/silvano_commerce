using System;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Settings;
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
    }
}
