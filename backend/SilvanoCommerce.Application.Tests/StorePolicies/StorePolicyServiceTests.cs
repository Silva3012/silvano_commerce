using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Settings;
using SilvanoCommerce.Application.StorePolicies;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.StorePolicies
{
    public class StorePolicyServiceTests
    {
        private readonly TestDbContext _db = new(new DbContextOptionsBuilder<TestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

        private readonly Accounts.AccountTestKit.FakeTenant _tenant = new();

        public StorePolicyServiceTests()
        {
            var store = new Store { Id = Guid.NewGuid(), Slug = "crumb-and-co", Name = "Crumb & Co", Status = StoreStatus.Active };
            _db.Stores.Add(store);
            _db.SaveChanges();
            _tenant.SetStore(store.Id);
        }

        private StorePolicyService Sut() => new(_db, new StoreSettingsService(_db), _tenant);

        [Fact]
        public async Task NothingIsPublished_UntilTheOwnerSavesAPolicy()
        {
            Assert.Empty(await Sut().ListAsync());
            Assert.Null(await Sut().GetAsync(StorePolicyKind.Privacy));
        }

        [Fact]
        public async Task Save_PublishesThePolicy_AndSavingAgainReplacesIt()
        {
            var first = await Sut().SaveAsync(StorePolicyKind.Returns, new SaveStorePolicyRequest("  ## Returns\r\nWithin 7 days.  "));
            Assert.Equal("returns", first.Kind);
            Assert.Equal("Returns and refunds", first.Title);
            // Trimmed, with Windows line endings normalised.
            Assert.Equal("## Returns\nWithin 7 days.", first.Body);

            await Sut().SaveAsync(StorePolicyKind.Returns, new SaveStorePolicyRequest("Within 14 days."));

            Assert.Equal(1, await _db.StorePolicies.CountAsync());
            Assert.Equal("Within 14 days.", (await Sut().GetAsync(StorePolicyKind.Returns))!.Body);
        }

        [Fact]
        public async Task List_IsInAFixedOrder_PrivacyReturnsTerms()
        {
            await Sut().SaveAsync(StorePolicyKind.Terms, new SaveStorePolicyRequest("Terms."));
            await Sut().SaveAsync(StorePolicyKind.Privacy, new SaveStorePolicyRequest("Privacy."));
            await Sut().SaveAsync(StorePolicyKind.Returns, new SaveStorePolicyRequest("Returns."));

            Assert.Equal(["privacy", "returns", "terms"], (await Sut().ListAsync()).Select(p => p.Kind));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("   ")]
        public async Task Save_EmptyText_IsRejected(string? body)
        {
            await Assert.ThrowsAsync<ValidationException>(() => Sut().SaveAsync(StorePolicyKind.Privacy, new SaveStorePolicyRequest(body)));
            Assert.Empty(_db.StorePolicies);
        }

        [Fact]
        public async Task Save_TooLong_IsRejected()
        {
            await Assert.ThrowsAsync<ValidationException>(() =>
                Sut().SaveAsync(StorePolicyKind.Terms, new SaveStorePolicyRequest(new string('x', StorePolicyService.MaxBodyLength + 1))));
        }

        [Fact]
        public async Task Delete_Unpublishes_AndIsHarmlessWhenThereIsNone()
        {
            await Sut().SaveAsync(StorePolicyKind.Privacy, new SaveStorePolicyRequest("Privacy."));

            await Sut().DeleteAsync(StorePolicyKind.Privacy);
            await Sut().DeleteAsync(StorePolicyKind.Privacy);

            Assert.Null(await Sut().GetAsync(StorePolicyKind.Privacy));
        }

        [Fact]
        public async Task Template_UsesTheStoresNameAndContactDetails()
        {
            var settings = new StoreSettingsService(_db);
            await settings.UpdateAsync(new UpdateStoreSettingsRequest(
                "Amojo Africa", "Eyebrow", "Headline", "Subtext", "Search", "a DJ and event promoter"));
            await settings.UpdateContactAsync(new StoreContactDetails(Email: "hello@amojo.africa", Address: "12 Long Street\nCape Town"));

            var template = await Sut().GetTemplateAsync(StorePolicyKind.Privacy);

            Assert.Equal("privacy", template.Kind);
            Assert.Contains("Amojo Africa", template.Body);
            Assert.Contains("hello@amojo.africa", template.Body);
            Assert.Contains("12 Long Street, Cape Town", template.Body);
            Assert.Contains("POPIA", template.Body);
            // Templates aren't published: getting one saves nothing.
            Assert.Empty(_db.StorePolicies);
        }

        [Fact]
        public async Task Template_WithoutContactDetails_LeavesPlaceholders()
        {
            var template = await Sut().GetTemplateAsync(StorePolicyKind.Returns);

            Assert.Contains("[your email address]", template.Body);
            // No settings saved yet: the store's own name, never the platform's default "Silvano Commerce".
            Assert.Contains("Crumb & Co", template.Body);
            Assert.DoesNotContain("Silvano Commerce", template.Body.Replace("Silvano Commerce, the platform", ""));
            Assert.Contains("7 days", template.Body);
            Assert.Contains("6 months", template.Body);
        }

        [Fact]
        public void EveryKind_HasATemplateWithHeadings_AndNoLeadingIndentation()
        {
            foreach (var kind in StorePolicyKinds.All)
            {
                var body = StorePolicyTemplates.Build(kind, "Shop", StoreContactDetails.Empty);
                Assert.Contains("\n## ", body);
                Assert.DoesNotContain("\n ", body);
            }
        }

        [Theory]
        [InlineData("privacy", StorePolicyKind.Privacy)]
        [InlineData("RETURNS", StorePolicyKind.Returns)]
        [InlineData("terms", StorePolicyKind.Terms)]
        public void Kinds_ParseFromTheirUrlNames(string slug, StorePolicyKind expected)
        {
            Assert.True(StorePolicyKinds.TryParse(slug, out var kind));
            Assert.Equal(expected, kind);
        }

        [Theory]
        [InlineData("0")]
        [InlineData("cookies")]
        [InlineData("")]
        [InlineData(null)]
        public void Kinds_RejectAnythingElse(string? slug)
        {
            Assert.False(StorePolicyKinds.TryParse(slug, out _));
        }
    }
}
