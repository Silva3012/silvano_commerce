using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Auth;
using SilvanoCommerce.Application.Customers;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Accounts
{
    public class CustomerAccountServiceTests
    {
        private readonly AccountTestKit _kit = new();

        private async Task<Customer> AddGuestAsync(string email = "Jane@Example.com")
        {
            var (store, _) = await _kit.AddStoreWithOwnerAsync();
            var guest = new Customer { Id = Guid.NewGuid(), StoreId = store.Id, Name = "Jane", Email = email };
            _kit.Db.Customers.Add(guest);
            await _kit.Db.SaveChangesAsync();
            return guest;
        }

        /// <summary>Registers and follows the emailed link, returning the session.</summary>
        private async Task<LoginResponse> CreateAccountAsync(string email, string password = "customer-pw-1")
        {
            await _kit.Customers().RegisterAsync(new CustomerRegistrationRequest("Jane", email));
            return (await _kit.Customers().SetPasswordAsync(_kit.LastLinkToken(), password))!;
        }

        [Fact]
        public async Task Register_NewEmail_CreatesACustomerWithoutAPassword_AndEmailsTheLink()
        {
            await _kit.AddStoreWithOwnerAsync();

            await _kit.Customers().RegisterAsync(new CustomerRegistrationRequest(" Jane ", " Jane@Example.com "));

            var customer = await _kit.Db.Customers.SingleAsync();
            Assert.Equal("jane@example.com", customer.Email);
            Assert.Equal("Jane", customer.Name);
            Assert.Null(customer.PasswordHash);
            var email = Assert.Single(_kit.Email.Sent);
            Assert.Equal("jane@example.com", email.To);
            Assert.Contains("https://shop.test/s/crumb-and-co/account/set-password?token=", email.TextBody);
        }

        [Fact]
        public async Task Register_PastGuest_ReusesTheirCustomerRow_SoTheirOrdersComeWithTheAccount()
        {
            var guest = await AddGuestAsync("Jane@Example.com");

            var login = await CreateAccountAsync("jane@example.com");

            var customer = await _kit.Db.Customers.SingleAsync();
            Assert.Equal(guest.Id, customer.Id);
            Assert.Equal(Roles.Customer, login.Role);
            Assert.NotNull(customer.EmailVerifiedAt);
            Assert.True(_kit.Hasher.Verify(customer.PasswordHash, "customer-pw-1"));
        }

        [Fact]
        public async Task Register_ExistingAccount_SendsASignInReminderAndChangesNothing()
        {
            await AddGuestAsync();
            await CreateAccountAsync("jane@example.com");
            var hashBefore = (await _kit.Db.Customers.SingleAsync()).PasswordHash;

            await _kit.Customers().RegisterAsync(new CustomerRegistrationRequest("Someone Else", "jane@example.com"));

            var reminder = _kit.Email.Sent.Last();
            Assert.Contains("already have", reminder.Subject);
            Assert.Contains("/account/reset-password?token=", reminder.TextBody);
            Assert.Equal(hashBefore, (await _kit.Db.Customers.SingleAsync()).PasswordHash);
            Assert.Equal("Jane", (await _kit.Db.Customers.SingleAsync()).Name);
        }

        [Fact]
        public async Task SetPassword_LinkWorksOnce()
        {
            await _kit.AddStoreWithOwnerAsync();
            await _kit.Customers().RegisterAsync(new CustomerRegistrationRequest("Jane", "jane@example.com"));
            var token = _kit.LastLinkToken();

            Assert.NotNull(await _kit.Customers().SetPasswordAsync(token, "customer-pw-1"));
            Assert.Null(await _kit.Customers().SetPasswordAsync(token, "attacker-pw-1"));
            Assert.NotNull(await _kit.Customers().LoginAsync(new LoginRequest("jane@example.com", "customer-pw-1")));
        }

        [Fact]
        public async Task SetPassword_ShortPassword_IsRejected()
        {
            await _kit.AddStoreWithOwnerAsync();

            await Assert.ThrowsAsync<ValidationException>(() => _kit.Customers().SetPasswordAsync("whatever", "short"));
        }

        [Fact]
        public async Task Login_GuestWithoutAPassword_Fails()
        {
            await AddGuestAsync();

            Assert.Null(await _kit.Customers().LoginAsync(new LoginRequest("jane@example.com", "")));
            Assert.Null(await _kit.Customers().LoginAsync(new LoginRequest("jane@example.com", "anything-at-all")));
        }

        [Fact]
        public async Task Login_WrongPasswordOrUnknownEmail_Fails()
        {
            await AddGuestAsync();
            await CreateAccountAsync("jane@example.com");

            Assert.Null(await _kit.Customers().LoginAsync(new LoginRequest("jane@example.com", "wrong-password")));
            Assert.Null(await _kit.Customers().LoginAsync(new LoginRequest("nobody@example.com", "customer-pw-1")));
            Assert.NotNull(await _kit.Customers().LoginAsync(new LoginRequest("JANE@example.com", "customer-pw-1")));
        }

        [Fact]
        public async Task ForgotPassword_GuestWithoutAccount_GetsNoEmail()
        {
            await AddGuestAsync();

            await _kit.Customers().RequestPasswordResetAsync("jane@example.com");

            Assert.Empty(_kit.Email.Sent);
        }

        [Fact]
        public async Task ForgotPassword_AccountHolder_CanResetOnce()
        {
            await AddGuestAsync();
            await CreateAccountAsync("jane@example.com");

            await _kit.Customers().RequestPasswordResetAsync("jane@example.com");
            var token = _kit.LastLinkToken();

            Assert.True(await _kit.Customers().ResetPasswordAsync(token, "customer-pw-2"));
            Assert.False(await _kit.Customers().ResetPasswordAsync(token, "customer-pw-3"));
            Assert.NotNull(await _kit.Customers().LoginAsync(new LoginRequest("jane@example.com", "customer-pw-2")));
        }

        [Fact]
        public async Task SetPasswordLink_CantBeUsedAsAResetLink()
        {
            await _kit.AddStoreWithOwnerAsync();
            await _kit.Customers().RegisterAsync(new CustomerRegistrationRequest("Jane", "jane@example.com"));

            Assert.False(await _kit.Customers().ResetPasswordAsync(_kit.LastLinkToken(), "customer-pw-1"));
        }

        [Fact]
        public async Task Register_WhenEmailFails_StillCompletesNormally()
        {
            await _kit.AddStoreWithOwnerAsync();
            _kit.Email.Fail = true;

            await _kit.Customers().RegisterAsync(new CustomerRegistrationRequest("Jane", "jane@example.com"));
        }

        [Fact]
        public async Task GetProfile_OnlyForAccountHolders()
        {
            var guest = await AddGuestAsync();
            Assert.Null(await _kit.Customers().GetProfileAsync(guest.Id));

            await CreateAccountAsync("jane@example.com");

            Assert.Equal(new CustomerProfileDto("Jane", "Jane@Example.com"), await _kit.Customers().GetProfileAsync(guest.Id));
        }
    }
}
