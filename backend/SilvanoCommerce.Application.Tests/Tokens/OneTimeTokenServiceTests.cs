using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Tokens;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Tokens
{
    public class OneTimeTokenServiceTests
    {
        private class ManualClock(DateTimeOffset now) : TimeProvider
        {
            public DateTimeOffset Now { get; set; } = now;
            public override DateTimeOffset GetUtcNow() => Now;
        }

        private static readonly Guid StoreId = Guid.NewGuid();
        private static readonly Guid SubjectId = Guid.NewGuid();
        private const OneTimeTokenPurpose Purpose = OneTimeTokenPurpose.AdminPasswordReset;

        private readonly TestDbContext _db = new(new DbContextOptionsBuilder<TestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        private readonly ManualClock _clock = new(new DateTimeOffset(2026, 11, 4, 12, 0, 0, TimeSpan.Zero));

        private OneTimeTokenService Sut() => new(_db, _clock);

        [Fact]
        public async Task Redeem_ValidToken_ReturnsItsStoreAndSubject()
        {
            var raw = await Sut().IssueAsync(StoreId, Purpose, SubjectId, TimeSpan.FromHours(1));

            var redeemed = await Sut().RedeemAsync(Purpose, raw);

            Assert.Equal(new RedeemedToken(StoreId, SubjectId), redeemed);
        }

        [Fact]
        public async Task Issue_StoresOnlyAHash_NeverTheRawToken()
        {
            var raw = await Sut().IssueAsync(StoreId, Purpose, SubjectId, TimeSpan.FromHours(1));

            var row = await _db.OneTimeTokens.SingleAsync();
            Assert.NotEqual(raw, row.TokenHash);
            Assert.DoesNotContain(raw, row.TokenHash);
            Assert.Equal(64, row.TokenHash.Length);
            Assert.True(raw.Length >= 43, "32 random bytes, base64url-encoded");
        }

        [Fact]
        public async Task Redeem_Twice_OnlyTheFirstSucceeds()
        {
            var raw = await Sut().IssueAsync(StoreId, Purpose, SubjectId, TimeSpan.FromHours(1));

            Assert.NotNull(await Sut().RedeemAsync(Purpose, raw));
            Assert.Null(await Sut().RedeemAsync(Purpose, raw));
        }

        [Fact]
        public async Task Redeem_AfterExpiry_Fails()
        {
            var raw = await Sut().IssueAsync(StoreId, Purpose, SubjectId, TimeSpan.FromHours(1));

            _clock.Now = _clock.Now.AddHours(1);

            Assert.Null(await Sut().RedeemAsync(Purpose, raw));
        }

        [Fact]
        public async Task Redeem_ForADifferentPurpose_FailsAndLeavesTheTokenUsable()
        {
            var raw = await Sut().IssueAsync(StoreId, Purpose, SubjectId, TimeSpan.FromHours(1));

            Assert.Null(await Sut().RedeemAsync(OneTimeTokenPurpose.StaffInvite, raw));
            Assert.NotNull(await Sut().RedeemAsync(Purpose, raw));
        }

        [Theory]
        [InlineData("")]
        [InlineData("not-a-real-token")]
        public async Task Redeem_UnknownToken_Fails(string raw)
        {
            await Sut().IssueAsync(StoreId, Purpose, SubjectId, TimeSpan.FromHours(1));

            Assert.Null(await Sut().RedeemAsync(Purpose, raw));
        }

        [Fact]
        public async Task Issue_Again_InvalidatesTheEarlierLinkForThatSubject()
        {
            var first = await Sut().IssueAsync(StoreId, Purpose, SubjectId, TimeSpan.FromHours(1));
            var second = await Sut().IssueAsync(StoreId, Purpose, SubjectId, TimeSpan.FromHours(1));

            Assert.Null(await Sut().RedeemAsync(Purpose, first));
            Assert.NotNull(await Sut().RedeemAsync(Purpose, second));
        }

        [Fact]
        public async Task Issue_ForAnotherSubject_LeavesExistingLinksAlone()
        {
            var mine = await Sut().IssueAsync(StoreId, Purpose, SubjectId, TimeSpan.FromHours(1));
            await Sut().IssueAsync(StoreId, Purpose, Guid.NewGuid(), TimeSpan.FromHours(1));

            Assert.NotNull(await Sut().RedeemAsync(Purpose, mine));
        }
    }
}
