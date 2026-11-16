using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Stores;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Accounts
{
    public class AbandonedSignupServiceTests
    {
        private class ManualClock(DateTimeOffset now) : TimeProvider
        {
            public DateTimeOffset Now { get; set; } = now;
            public override DateTimeOffset GetUtcNow() => Now;
        }

        private readonly AccountTestKit _kit = new();
        private readonly ManualClock _clock = new(DateTimeOffset.UtcNow);

        private AbandonedSignupService Sut(AccountTestKit.FakeTenant? tenant = null) => new(_kit.Db, tenant ?? _kit.Tenant, _clock);

        private async Task<Guid> SignUpAsync(string slug = "crumb-and-co")
        {
            await _kit.Signup().SignUpAsync(new StoreSignupRequest("Crumb & Co", slug, "owner@crumb.test", "long-enough-pw"));
            return (await _kit.Db.Stores.SingleAsync(s => s.Slug == slug)).Id;
        }

        [Fact]
        public async Task PendingStore_IsOnlyAbandonedOnceItsLinkHasExpired()
        {
            var storeId = await SignUpAsync();

            _clock.Now = DateTimeOffset.UtcNow.AddHours(23);
            Assert.Empty(await Sut().FindAbandonedAsync());

            _clock.Now = DateTimeOffset.UtcNow.AddHours(25);
            Assert.Equal([storeId], await Sut().FindAbandonedAsync());
        }

        [Fact]
        public async Task PendingStore_WithAResentLinkStillValid_IsNotAbandoned_UntilThatLinkExpires()
        {
            var storeId = await SignUpAsync();
            // The signup was 20 hours ago, and its first link has 4 hours left.
            var store = await _kit.Db.Stores.SingleAsync();
            store.CreatedAt = DateTime.UtcNow.AddHours(-20);
            (await _kit.Db.OneTimeTokens.SingleAsync()).ExpiresAt = DateTime.UtcNow.AddHours(4);
            await _kit.Db.SaveChangesAsync();

            // The owner asks for a new link, valid for 24 hours from now.
            await _kit.Signup().ResendVerificationAsync(new ResendStoreVerificationRequest("crumb-and-co", "owner@crumb.test"));

            // 5 hours on, the signup is 25 hours old and the first link has expired, but the new one still works.
            _clock.Now = DateTimeOffset.UtcNow.AddHours(5);
            Assert.Empty(await Sut().FindAbandonedAsync());
            Assert.False(await Sut().DeleteAsync(storeId));

            _clock.Now = DateTimeOffset.UtcNow.AddHours(25);
            Assert.Equal([storeId], await Sut().FindAbandonedAsync());
            Assert.True(await Sut().DeleteAsync(storeId));
        }

        [Fact]
        public async Task Delete_RemovesTheStoreItsOwnerSettingsAndLinks_AndFreesTheAddress()
        {
            var storeId = await SignUpAsync();
            _clock.Now = DateTimeOffset.UtcNow.AddHours(25);

            Assert.True(await Sut().DeleteAsync(storeId));

            Assert.Empty(_kit.Db.Stores);
            Assert.Empty(_kit.Db.Users);
            Assert.Empty(_kit.Db.StoreSettings);
            Assert.Empty(_kit.Db.OneTimeTokens);
            Assert.True((await _kit.Signup().CheckSlugAsync("crumb-and-co")).Available);
        }

        [Fact]
        public async Task VerifiedStore_IsNeverAbandoned()
        {
            var storeId = await SignUpAsync();
            await _kit.Signup().VerifyAsync(_kit.LastLinkToken());
            _clock.Now = DateTimeOffset.UtcNow.AddDays(30);

            Assert.Empty(await Sut().FindAbandonedAsync());
            Assert.False(await Sut().DeleteAsync(storeId));
            Assert.Equal(StoreStatus.Active, (await _kit.Db.Stores.SingleAsync()).Status);
        }

        [Fact]
        public async Task Delete_BeforeTheLinkExpires_DeletesNothing()
        {
            var storeId = await SignUpAsync();

            Assert.False(await Sut().DeleteAsync(storeId));
            Assert.Single(_kit.Db.Stores);
        }

        [Fact]
        public async Task Delete_LeavesOtherStoresAlone()
        {
            var (other, otherOwner) = await _kit.AddStoreWithOwnerAsync("other-shop");
            var tenant = new AccountTestKit.FakeTenant();
            var storeId = await SignUpAsync("abandoned-shop");
            _clock.Now = DateTimeOffset.UtcNow.AddHours(25);
            tenant.SetStore(storeId);

            Assert.True(await Sut(tenant).DeleteAsync(storeId));

            Assert.Equal([other.Id], await _kit.Db.Stores.Select(s => s.Id).ToListAsync());
            Assert.Equal([otherOwner.Id], await _kit.Db.Users.Select(u => u.Id).ToListAsync());
        }

        [Fact]
        public async Task Delete_StoreWithUnexpectedData_IsLeftForAPersonToCheck()
        {
            var storeId = await SignUpAsync();
            _kit.Db.Categories.Add(new Category { Id = Guid.NewGuid(), StoreId = storeId, Name = "Bread", IsActive = true });
            await _kit.Db.SaveChangesAsync();
            _clock.Now = DateTimeOffset.UtcNow.AddHours(25);

            Assert.False(await Sut().DeleteAsync(storeId));
            Assert.Single(_kit.Db.Stores);
        }

        [Fact]
        public async Task Delete_WithoutThatStoreSetAsCurrent_Throws()
        {
            var storeId = await SignUpAsync();
            var elsewhere = new AccountTestKit.FakeTenant();
            elsewhere.SetStore(Guid.NewGuid());

            await Assert.ThrowsAsync<InvalidOperationException>(() => Sut(elsewhere).DeleteAsync(storeId));
        }
    }
}
