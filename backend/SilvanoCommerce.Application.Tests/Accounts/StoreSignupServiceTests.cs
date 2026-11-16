using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Stores;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Accounts
{
    public class StoreSignupServiceTests
    {
        private readonly AccountTestKit _kit = new();

        private static StoreSignupRequest Request(string slug = "crumb-and-co", string password = "long-enough-pw") =>
            new("Crumb & Co", slug, "Owner@Crumb.test", password);

        [Fact]
        public async Task SignUp_CreatesPendingStoreOwnerAndSettings_AndEmailsTheLink()
        {
            var result = await _kit.Signup().SignUpAsync(Request());

            Assert.Equal("crumb-and-co", result.Slug);
            var store = await _kit.Db.Stores.SingleAsync();
            Assert.Equal(StoreStatus.PendingVerification, store.Status);
            Assert.Equal("Crumb & Co", store.Name);
            var owner = await _kit.Db.Users.SingleAsync();
            Assert.Equal(UserRole.Owner, owner.Role);
            Assert.Equal("owner@crumb.test", owner.Email);
            Assert.True(_kit.Hasher.Verify(owner.PasswordHash, "long-enough-pw"));
            Assert.Equal("Crumb & Co", (await _kit.Db.StoreSettings.SingleAsync()).StoreName);

            var email = Assert.Single(_kit.Email.Sent);
            Assert.Equal("owner@crumb.test", email.To);
            Assert.Contains("https://shop.test/signup/verify?token=", email.TextBody);
        }

        [Fact]
        public async Task Verify_OpensTheStoreAndSignsTheOwnerIn_Once()
        {
            await _kit.Signup().SignUpAsync(Request());
            var token = _kit.LastLinkToken();

            var verified = await _kit.Signup().VerifyAsync(token);

            Assert.NotNull(verified);
            Assert.Equal("crumb-and-co", verified!.Slug);
            Assert.Equal("Owner", verified.Login.Role);
            Assert.Equal(StoreStatus.Active, (await _kit.Db.Stores.SingleAsync()).Status);
            Assert.Null(await _kit.Signup().VerifyAsync(token));
        }

        [Fact]
        public async Task Verify_GarbageToken_ReturnsNull()
        {
            await _kit.Signup().SignUpAsync(Request());

            Assert.Null(await _kit.Signup().VerifyAsync("not-a-token"));
            Assert.Equal(StoreStatus.PendingVerification, (await _kit.Db.Stores.SingleAsync()).Status);
        }

        [Fact]
        public async Task SignUp_WhenTheEmailCantBeSent_KeepsNothing()
        {
            _kit.Email.Fail = true;

            await Assert.ThrowsAsync<EmailUnavailableException>(() => _kit.Signup().SignUpAsync(Request()));

            Assert.Empty(_kit.Db.Stores);
            Assert.Empty(_kit.Db.Users);
            Assert.Empty(_kit.Db.StoreSettings);
            Assert.Empty(_kit.Db.OneTimeTokens);
            Assert.True((await _kit.Signup().CheckSlugAsync("crumb-and-co")).Available);
        }

        [Fact]
        public async Task ResendVerification_EmailsANewLink_ThatReplacesTheOldOne()
        {
            await _kit.Signup().SignUpAsync(Request());
            var firstToken = _kit.LastLinkToken();

            // Address and email are matched however the owner types them.
            await _kit.Signup().ResendVerificationAsync(new ResendStoreVerificationRequest(" Crumb-And-Co ", "OWNER@crumb.test "));

            Assert.Equal(2, _kit.Email.Sent.Count);
            var resent = _kit.Email.Sent.Last();
            Assert.Equal("owner@crumb.test", resent.To);
            Assert.Contains("Crumb & Co", resent.Subject);
            var secondToken = _kit.LastLinkToken();
            Assert.NotEqual(firstToken, secondToken);

            Assert.Null(await _kit.Signup().VerifyAsync(firstToken));
            Assert.NotNull(await _kit.Signup().VerifyAsync(secondToken));
            Assert.Equal(StoreStatus.Active, (await _kit.Db.Stores.SingleAsync()).Status);
        }

        [Theory]
        [InlineData("crumb-and-co", "someone-else@crumb.test")]
        [InlineData("no-such-store", "owner@crumb.test")]
        public async Task ResendVerification_WrongEmailOrUnknownStore_SendsNothing(string slug, string email)
        {
            await _kit.Signup().SignUpAsync(Request());

            await _kit.Signup().ResendVerificationAsync(new ResendStoreVerificationRequest(slug, email));

            Assert.Single(_kit.Email.Sent);
        }

        [Fact]
        public async Task ResendVerification_ForAnOpenStore_SendsNothing()
        {
            await _kit.Signup().SignUpAsync(Request());
            await _kit.Signup().VerifyAsync(_kit.LastLinkToken());

            await _kit.Signup().ResendVerificationAsync(new ResendStoreVerificationRequest("crumb-and-co", "owner@crumb.test"));

            Assert.Single(_kit.Email.Sent);
        }

        [Fact]
        public async Task ResendVerification_WhenTheEmailCantBeSent_KeepsTheEarlierLinkWorking()
        {
            await _kit.Signup().SignUpAsync(Request());
            var firstToken = _kit.LastLinkToken();
            _kit.Email.Fail = true;

            await Assert.ThrowsAsync<EmailUnavailableException>(() =>
                _kit.Signup().ResendVerificationAsync(new ResendStoreVerificationRequest("crumb-and-co", "owner@crumb.test")));

            // The service saves nothing; the request's DbContext (and its unsaved changes) ends with the request.
            _kit.Db.ChangeTracker.Clear();
            Assert.NotNull(await _kit.Signup().VerifyAsync(firstToken));
        }

        [Fact]
        public async Task SignUp_TakenSlug_IsRejected()
        {
            await _kit.AddStoreWithOwnerAsync("crumb-and-co");

            var ex = await Assert.ThrowsAsync<ValidationException>(() => _kit.Signup().SignUpAsync(Request("Crumb-And-Co")));
            Assert.Contains("taken", ex.Message);
        }

        [Fact]
        public async Task SignUp_ShortPassword_IsRejectedBeforeAnythingIsCreated()
        {
            await Assert.ThrowsAsync<ValidationException>(() => _kit.Signup().SignUpAsync(Request(password: "short")));

            Assert.Empty(_kit.Db.Stores);
            Assert.Empty(_kit.Email.Sent);
        }

        [Theory]
        [InlineData("ab", false)]
        [InlineData("crumb_and_co", false)]
        [InlineData("-crumb", false)]
        [InlineData("crumb--co", false)]
        [InlineData("crumb and co", false)]
        [InlineData("crumb-and-co", true)]
        [InlineData("  Bakery42  ", true)]
        public async Task CheckSlug_FollowsTheAddressRules(string slug, bool available)
        {
            var result = await _kit.Signup().CheckSlugAsync(slug);

            Assert.Equal(available, result.Available);
            Assert.Equal(available, result.Reason is null);
        }
    }
}
