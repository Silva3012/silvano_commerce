using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Team;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Accounts
{
    public class AccountServiceTests
    {
        private readonly AccountTestKit _kit = new();

        [Fact]
        public async Task ForgotPassword_KnownEmail_SendsAResetLinkForThisStore()
        {
            await _kit.AddStoreWithOwnerAsync();

            await _kit.Accounts().RequestPasswordResetAsync("  OWNER@crumb.test ");

            var email = Assert.Single(_kit.Email.Sent);
            Assert.Equal("owner@crumb.test", email.To);
            Assert.Contains("https://shop.test/s/crumb-and-co/admin/reset-password?token=", email.TextBody);
        }

        [Fact]
        public async Task ForgotPassword_UnknownEmail_SendsNothingAndDoesNotThrow()
        {
            await _kit.AddStoreWithOwnerAsync();

            await _kit.Accounts().RequestPasswordResetAsync("nobody@crumb.test");

            Assert.Empty(_kit.Email.Sent);
        }

        [Fact]
        public async Task ForgotPassword_WhenEmailFails_StillCompletesNormally()
        {
            // Throwing here would tell the caller the address has an account.
            await _kit.AddStoreWithOwnerAsync();
            _kit.Email.Fail = true;

            await _kit.Accounts().RequestPasswordResetAsync("owner@crumb.test");
        }

        [Fact]
        public async Task ResetPassword_ChangesThePassword_AndTheLinkWorksOnce()
        {
            var (_, owner) = await _kit.AddStoreWithOwnerAsync();
            await _kit.Accounts().RequestPasswordResetAsync(owner.Email);
            var token = _kit.LastLinkToken();

            Assert.True(await _kit.Accounts().ResetPasswordAsync(token, "a-brand-new-password"));
            Assert.False(await _kit.Accounts().ResetPasswordAsync(token, "another-new-password"));

            Assert.NotNull(await _kit.Auth.LoginAsync(new("owner@crumb.test", "a-brand-new-password")));
            Assert.Null(await _kit.Auth.LoginAsync(new("owner@crumb.test", "owner-password-1")));
        }

        [Fact]
        public async Task ResetPassword_LinkFromAnotherStore_IsRejectedAndNotUsedUp()
        {
            var (_, owner) = await _kit.AddStoreWithOwnerAsync();
            await _kit.Accounts().RequestPasswordResetAsync(owner.Email);
            var token = _kit.LastLinkToken();

            var elsewhere = new AccountTestKit.FakeTenant();
            elsewhere.SetStore(Guid.NewGuid());
            var otherStoreAccounts = new Application.Accounts.AccountService(
                _kit.Db, elsewhere, _kit.Hasher, _kit.Tokens, _kit.Email, new AccountTestKit.FakeLinks(), _kit.Auth,
                Microsoft.Extensions.Logging.Abstractions.NullLogger<Application.Accounts.AccountService>.Instance);

            Assert.False(await otherStoreAccounts.ResetPasswordAsync(token, "hijacked-password"));
            Assert.True(await _kit.Accounts().ResetPasswordAsync(token, "a-brand-new-password"));
        }

        [Fact]
        public async Task ResetPassword_ShortPassword_IsRejected()
        {
            await _kit.AddStoreWithOwnerAsync();

            await Assert.ThrowsAsync<ValidationException>(() => _kit.Accounts().ResetPasswordAsync("whatever", "short"));
        }

        [Fact]
        public async Task AcceptInvite_SetsThePasswordAndSignsTheStaffMemberIn()
        {
            await _kit.AddStoreWithOwnerAsync();
            await _kit.Team().InviteAsync(new InviteStaffRequest("New.Staff@crumb.test"));
            var token = _kit.LastLinkToken();

            var login = await _kit.Accounts().AcceptInviteAsync(token, "staff-password-1");

            Assert.NotNull(login);
            Assert.Equal("Staff", login!.Role);
            Assert.Equal("new.staff@crumb.test", login.Email);
            Assert.NotNull(await _kit.Auth.LoginAsync(new("new.staff@crumb.test", "staff-password-1")));
            Assert.Null(await _kit.Accounts().AcceptInviteAsync(token, "staff-password-2"));
        }

        [Fact]
        public async Task AcceptInvite_AfterTheInviteWasCancelled_Fails()
        {
            await _kit.AddStoreWithOwnerAsync();
            var invited = await _kit.Team().InviteAsync(new InviteStaffRequest("new.staff@crumb.test"));
            var token = _kit.LastLinkToken();
            await _kit.Team().RemoveAsync(invited.Id);

            Assert.Null(await _kit.Accounts().AcceptInviteAsync(token, "staff-password-1"));
            Assert.Equal(UserRole.Owner, (await _kit.Db.Users.SingleAsync()).Role);
        }
    }
}
