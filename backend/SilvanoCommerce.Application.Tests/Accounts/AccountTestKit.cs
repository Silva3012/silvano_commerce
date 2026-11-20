using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Accounts;
using SilvanoCommerce.Application.Auth;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Application.Stores;
using SilvanoCommerce.Application.Team;
using SilvanoCommerce.Application.Tokens;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Tests.Accounts
{
    /// <summary>
    /// Real services over an in-memory database, with fakes for email, links, tokens and the current store.
    /// Store isolation itself is enforced by the real DbContext and covered by the integration tests.
    /// </summary>
    public class AccountTestKit
    {
        public class FakeTenant : ITenantContext
        {
            public Guid? StoreId { get; private set; }
            public void SetStore(Guid storeId) => StoreId = storeId;
        }

        public class RecordingEmailSender : IEmailSender
        {
            public List<EmailMessage> Sent { get; } = [];
            public bool Fail { get; set; }

            public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
            {
                if (Fail) throw new EmailUnavailableException("Email could not be sent.");
                Sent.Add(message);
                return Task.CompletedTask;
            }
        }

        /// <summary>Readable status-page keys: "store.order" (the real ones are sealed with Data Protection).</summary>
        public class FakeOrderStatusKeys : IOrderStatusKeys
        {
            public string Create(Guid storeId, Guid orderId) => $"{storeId:N}.{orderId:N}";

            public bool TryRead(string key, out Guid storeId, out Guid orderId)
            {
                storeId = orderId = Guid.Empty;
                var parts = key.Split('.');
                return parts.Length == 2 && Guid.TryParseExact(parts[0], "N", out storeId) && Guid.TryParseExact(parts[1], "N", out orderId);
            }
        }

        public class FakeLinks : IAccountLinks
        {
            public string StoreVerification(string token) => $"https://shop.test/signup/verify?token={token}";
            public string StaffInvite(string storeSlug, string token) => $"https://shop.test/s/{storeSlug}/admin/accept-invite?token={token}";
            public string PasswordReset(string storeSlug, string token) => $"https://shop.test/s/{storeSlug}/admin/reset-password?token={token}";
            public string CustomerSetPassword(string storeSlug, string token) => $"https://shop.test/s/{storeSlug}/account/set-password?token={token}";
            public string CustomerPasswordReset(string storeSlug, string token) => $"https://shop.test/s/{storeSlug}/account/reset-password?token={token}";
            public string CustomerOrders(string storeSlug) => $"https://shop.test/s/{storeSlug}/account";
            public string OrderStatus(string storeSlug, Guid orderId, string key) => $"https://shop.test/s/{storeSlug}/orders/{orderId}?key={key}";
            public string AdminOrder(string storeSlug, Guid orderId) => $"https://shop.test/s/{storeSlug}/admin/orders/{orderId}";
        }

        private class FakeTokenGenerator : ITokenGenerator
        {
            public AccessToken Generate(TokenSubject subject) => new($"session-for-{subject.Email}", DateTime.UtcNow.AddHours(1));
        }

        public TestDbContext Db { get; } = new(new DbContextOptionsBuilder<TestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        public FakeTenant Tenant { get; } = new();
        public RecordingEmailSender Email { get; } = new();
        public Pbkdf2PasswordHasher Hasher { get; } = new();

        public OneTimeTokenService Tokens => new(Db, TimeProvider.System);
        public AuthService Auth => new(Db, Hasher, new FakeTokenGenerator());

        public StoreSignupService Signup() => new(Db, Tenant, Hasher, Tokens, Email, new FakeLinks(), Auth);
        public AccountService Accounts() => new(Db, Tenant, Hasher, Tokens, Email, new FakeLinks(), Auth, NullLogger<AccountService>.Instance);
        public TeamService Team() => new(Db, Tenant, Tokens, Email, new FakeLinks());
        public Customers.CustomerAccountService Customers() => new(
            Db, Tenant, Hasher, new FakeTokenGenerator(), Tokens, Email, new FakeLinks(), TimeProvider.System,
            NullLogger<Customers.CustomerAccountService>.Instance);

        /// <summary>An open store with an owner, set as the current store.</summary>
        public async Task<(Store Store, User Owner)> AddStoreWithOwnerAsync(string slug = "crumb-and-co", string password = "owner-password-1")
        {
            var store = new Store { Id = Guid.NewGuid(), Slug = slug, Name = "Crumb & Co", Status = StoreStatus.Active };
            var owner = new User { Id = Guid.NewGuid(), StoreId = store.Id, Email = "owner@crumb.test", PasswordHash = Hasher.Hash(password), Role = UserRole.Owner };
            Db.Stores.Add(store);
            Db.Users.Add(owner);
            await Db.SaveChangesAsync();
            Tenant.SetStore(store.Id);
            return (store, owner);
        }

        /// <summary>The token at the end of the most recent email's link.</summary>
        public string LastLinkToken() =>
            Email.Sent.Last().TextBody.Split("token=")[1].Split(new[] { '\r', '\n' }, 2)[0];
    }
}
