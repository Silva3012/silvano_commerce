using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SilvanoCommerce.Api.Payments;
using SilvanoCommerce.Application.Auth;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Application.Payments;
using SilvanoCommerce.Domain.Entities;
using SilvanoCommerce.Infrastructure.Payments;
using SilvanoCommerce.Infrastructure.Persistence;
using SilvanoCommerce.Infrastructure.Tenancy;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    /// <summary>
    /// PayFast payments end to end on real Postgres: the owner connects PayFast's sandbox test merchant, a shopper's
    /// order waits for payment, and a signed ITN (posted with no store header, as PayFast does) marks it paid. Only
    /// PayFast's validate call is faked. Uses its own store so the default store keeps taking test orders.
    /// </summary>
    [Collection("Postgres")]
    public class PaymentFlowTests(PostgresWebApplicationFactory factory)
    {
        private const string Slug = "pay-store";
        private const string OwnerEmail = "owner@pay-store.test";
        private const string StaffEmail = "staff@pay-store.test";
        private const string Password = "Pay-Store-Pass-789!";

        private static readonly SemaphoreSlim SeedLock = new(1, 1);
        private static (Guid StoreId, Guid VariantId)? _store;

        private class FakePayFastValidate : HttpMessageHandler
        {
            public int Calls;
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Interlocked.Increment(ref Calls);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("VALID") });
            }
        }

        private readonly FakePayFastValidate _payFast = new();
        private readonly StoreOnboardingTests.CapturingEmailSender _emails = new();

        private WebApplicationFactory<Program> App() => factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.AddHttpClient<PayFastGateway>().ConfigurePrimaryHttpMessageHandler(() => _payFast);
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(_emails);
            }));

        private SilvanoCommerceDbContext Db(Guid? storeId = null)
        {
            var tenant = new TenantContext();
            if (storeId is not null) tenant.SetStore(storeId.Value);
            return new SilvanoCommerceDbContext(
                new DbContextOptionsBuilder<SilvanoCommerceDbContext>().UseNpgsql(factory.ConnectionString).Options, tenant);
        }

        /// <summary>An open store with an owner, a staff member and a dress (100 in stock, enough for every test here).</summary>
        private async Task<(Guid StoreId, Guid VariantId)> StoreAsync()
        {
            await SeedLock.WaitAsync();
            try
            {
                if (_store is not null) return _store.Value;

                var storeId = Guid.NewGuid();
                await using var db = Db(storeId);
                var hasher = new Pbkdf2PasswordHasher();
                db.Stores.Add(new Store { Id = storeId, Slug = Slug, Name = "Pay Store", Status = StoreStatus.Active });
                var category = new Category { Id = Guid.NewGuid(), Name = "Dresses", IsActive = true };
                var product = new Product { Id = Guid.NewGuid(), Name = "Linen Wrap Dress", Category = category, BasePrice = 899m, IsActive = true };
                var variant = new ProductVariant { Id = Guid.NewGuid(), Product = product, Sku = "LWD-SAN-M", Price = 899m, IsActive = true };
                db.AddRange(category, product, variant);
                db.Inventories.Add(new Inventory { Id = Guid.NewGuid(), ProductVariant = variant, Quantity = 100 });
                db.Users.Add(new User { Id = Guid.NewGuid(), Email = OwnerEmail, PasswordHash = hasher.Hash(Password), Role = UserRole.Owner });
                db.Users.Add(new User { Id = Guid.NewGuid(), Email = StaffEmail, PasswordHash = hasher.Hash(Password), Role = UserRole.Staff });
                await db.SaveChangesAsync();
                _store = (storeId, variant.Id);
                return _store.Value;
            }
            finally
            {
                SeedLock.Release();
            }
        }

        private static HttpClient ForStore(WebApplicationFactory<Program> app)
        {
            var client = app.CreateClient();
            client.DefaultRequestHeaders.Remove("X-Store");
            client.DefaultRequestHeaders.Add("X-Store", Slug);
            return client;
        }

        private static async Task<HttpClient> SignedInAsync(WebApplicationFactory<Program> app, string email)
        {
            var client = ForStore(app);
            var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, Password));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.AccessToken);
            return client;
        }

        /// <summary>A store's own PayFast sandbox account, as the owner enters it on the payments page.</summary>
        private static readonly (string MerchantId, string MerchantKey, string Passphrase) SandboxAccount = ("10012345", "a1b2c3d4e5f6g", "test-passphrase");

        private static Task<HttpResponseMessage> ConnectPayFastAsync(HttpClient owner) =>
            owner.PutAsJsonAsync("/api/store-payments/payfast",
                new { merchantId = SandboxAccount.MerchantId, merchantKey = SandboxAccount.MerchantKey, passphrase = SandboxAccount.Passphrase });

        private async Task<OrderDto> PlacePaidStoreOrderAsync(WebApplicationFactory<Program> app, string shopperEmail, int quantity = 1)
        {
            var (_, variantId) = await StoreAsync();
            var owner = await SignedInAsync(app, OwnerEmail);
            Assert.Equal(HttpStatusCode.OK, (await ConnectPayFastAsync(owner)).StatusCode);

            var response = await ForStore(app).PostAsJsonAsync("/api/orders",
                new CreateOrderRequest("Thandi Shopper", shopperEmail, [new CreateOrderItemRequest(variantId, quantity)], "082 123 4567"));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<OrderDto>())!;
        }

        /// <summary>An ITN as PayFast would post it for this order, signed with the store's sandbox passphrase.</summary>
        private static FormUrlEncodedContent SignedItn(Guid orderId, decimal amount, string? passphrase = null)
        {
            var fields = new List<KeyValuePair<string, string>>
            {
                new("m_payment_id", orderId.ToString()),
                new("pf_payment_id", "2001234"),
                new("payment_status", "COMPLETE"),
                new("item_name", "Order from Pay Store"),
                new("amount_gross", amount.ToString("F2", CultureInfo.InvariantCulture)),
                new("merchant_id", SandboxAccount.MerchantId),
            };
            var paramString = string.Join("&", fields.Select(f => $"{f.Key}={PayFastGateway.UrlEncode(f.Value)}"))
                + $"&passphrase={PayFastGateway.UrlEncode(passphrase ?? SandboxAccount.Passphrase)}";
            fields.Add(new("signature", Convert.ToHexStringLower(MD5.HashData(Encoding.UTF8.GetBytes(paramString)))));
            return new FormUrlEncodedContent(fields);
        }

        /// <summary>PayFast sends no X-Store header.</summary>
        private static Task<HttpResponseMessage> PostItnAsync(WebApplicationFactory<Program> app, FormUrlEncodedContent itn)
        {
            var client = app.CreateClient();
            client.DefaultRequestHeaders.Remove("X-Store");
            return client.PostAsync("/api/payment-notifications/payfast", itn);
        }

        private static async Task<OrderPaymentDto> PaymentOfAsync(WebApplicationFactory<Program> app, Guid orderId) =>
            (await ForStore(app).GetFromJsonAsync<OrderPaymentDto>($"/api/payments/orders/{orderId}"))!;

        [Fact]
        public async Task AVerifiedItn_MarksTheOrderPaid_AndOnlyThenSendsTheEmails()
        {
            var app = App();
            var shopper = $"pay-{Guid.NewGuid():N}"[..16] + "@example.com";

            var order = await PlacePaidStoreOrderAsync(app, shopper);

            Assert.Equal("PayFast", (await ForStore(app).GetFromJsonAsync<SilvanoCommerce.Api.Controllers.PaymentMethodDto>("/api/payments/method"))!.Provider);
            Assert.Equal("AwaitingPayment", order.PaymentStatus);
            Assert.Equal("https://sandbox.payfast.co.za/eng/process", order.Payment!.ActionUrl);
            Assert.Equal("http://localhost:5172/api/payment-notifications/payfast", order.Payment.Fields.Single(f => f.Name == "notify_url").Value);
            await Task.Delay(500);
            Assert.Empty(_emails.To(shopper));

            var itnResponse = await PostItnAsync(app, SignedItn(order.Id, order.TotalAmount));

            Assert.Equal(HttpStatusCode.OK, itnResponse.StatusCode);
            Assert.Equal(1, _payFast.Calls);
            Assert.Equal(new OrderPaymentDto(order.Id, "Paid", "Pending"), await PaymentOfAsync(app, order.Id));
            for (var i = 0; i < 50 && _emails.To(shopper).Count == 0; i++) await Task.Delay(100);
            Assert.Contains("Paid with PayFast", Assert.Single(_emails.To(shopper)).TextBody);
        }

        [Fact]
        public async Task AForgedItn_ChangesNothing()
        {
            var app = App();
            var order = await PlacePaidStoreOrderAsync(app, "forged@example.com");

            var response = await PostItnAsync(app, SignedItn(order.Id, order.TotalAmount, passphrase: "guessed"));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(0, _payFast.Calls);
            Assert.Equal("AwaitingPayment", (await PaymentOfAsync(app, order.Id)).PaymentStatus);
        }

        [Fact]
        public async Task CancellingOnPayFast_ReleasesTheStock_AndTheOrderIsInvisibleToOtherStores()
        {
            var app = App();
            var (storeId, variantId) = await StoreAsync();
            int Stock() { using var db = Db(storeId); return db.Inventories.Single(i => i.ProductVariantId == variantId).Quantity; }
            var order = await PlacePaidStoreOrderAsync(app, "cancel@example.com", quantity: 2);
            var reserved = Stock();

            var otherStore = app.CreateClient(); // the default store
            Assert.Equal(HttpStatusCode.NotFound, (await otherStore.PostAsync($"/api/payments/orders/{order.Id}/release", null)).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await ForStore(app).PostAsync($"/api/payments/orders/{order.Id}/release", null)).StatusCode);

            Assert.Equal(reserved + 2, Stock());
            Assert.Equal("Cancelled", (await PaymentOfAsync(app, order.Id)).Status);
        }

        [Fact]
        public async Task AnOrderNeverPaid_IsReleasedByTheExpiryJob()
        {
            var app = App();
            var (storeId, _) = await StoreAsync();
            var order = await PlacePaidStoreOrderAsync(app, "expired@example.com");
            await using (var db = Db(storeId))
            {
                var row = await db.Orders.SingleAsync(o => o.Id == order.Id);
                row.CreatedAt = DateTime.UtcNow.AddHours(-2);
                await db.SaveChangesAsync();
            }

            var released = await app.Services.GetRequiredService<UnpaidOrderExpiry>().RunOnceAsync();

            Assert.True(released >= 1);
            Assert.Equal("Cancelled", (await PaymentOfAsync(app, order.Id)).Status);
        }

        [Fact]
        public async Task OnlyTheOwner_CanSeeOrChangeTheGateway()
        {
            var app = App();
            await StoreAsync();

            Assert.Equal(HttpStatusCode.Unauthorized, (await ForStore(app).GetAsync("/api/store-payments")).StatusCode);
            var staff = await SignedInAsync(app, StaffEmail);
            Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync("/api/store-payments")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await ConnectPayFastAsync(staff)).StatusCode);
            var owner = await SignedInAsync(app, OwnerEmail);
            Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync("/api/store-payments")).StatusCode);
        }

        [Fact]
        public async Task TheGatewayKey_IsStoredEncrypted_WithItsEncryptionKeysInTheDatabase()
        {
            var app = App();
            var (storeId, _) = await StoreAsync();
            var owner = await SignedInAsync(app, OwnerEmail);
            await ConnectPayFastAsync(owner);

            await using var db = Db(storeId);
            var row = await db.StorePaymentConnections.SingleAsync(c => c.Provider == "PayFast");
            Assert.DoesNotContain(SandboxAccount.MerchantKey, row.Secrets);
            Assert.Contains(SandboxAccount.MerchantId, row.Settings);
            Assert.DoesNotContain(SandboxAccount.Passphrase, row.Secrets);
            Assert.True(await db.DataProtectionKeys.AnyAsync());
        }
    }
}
