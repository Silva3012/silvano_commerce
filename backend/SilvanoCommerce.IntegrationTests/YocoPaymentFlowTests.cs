using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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
    /// A store with two gateways, end to end on real Postgres: the owner connects Yoco (which registers a webhook) next
    /// to PayFast, the shopper chooses Yoco, is sent to the checkout Yoco created, and a signed webhook (posted with no
    /// store header, as Yoco does) marks the order paid. Yoco's API is faked at the HTTP level. Own store.
    /// </summary>
    [Collection("Postgres")]
    public class YocoPaymentFlowTests(PostgresWebApplicationFactory factory)
    {
        private const string Slug = "yoco-store";
        private const string OwnerEmail = "owner@yoco-store.test";
        private const string StaffEmail = "staff@yoco-store.test";
        private const string Password = "Yoco-Store-Pass-456!";
        private const string WebhookSecret = "whsec_c2lsdmFuby15b2NvLWZsb3ctc2lnbmluZy1rZXk=";

        private static readonly SemaphoreSlim SeedLock = new(1, 1);
        private static (Guid StoreId, Guid VariantId)? _store;

        private readonly YocoGatewayTests.FakeYoco _yoco = new();
        private readonly StoreOnboardingTests.CapturingEmailSender _emails = new();

        private WebApplicationFactory<Program> App()
        {
            var checkouts = 0;
            _yoco.Respond = request => request.RequestUri!.AbsolutePath switch
            {
                "/api/webhooks" => YocoGatewayTests.FakeYoco.Json(HttpStatusCode.OK,
                    $$"""{"id":"wh_{{Guid.NewGuid():N}}","mode":"test","secret":"{{WebhookSecret}}"}"""),
                "/api/checkouts" => YocoGatewayTests.FakeYoco.Json(HttpStatusCode.OK,
                    $$"""{"id":"ch_{{Interlocked.Increment(ref checkouts)}}_{{Guid.NewGuid():N}}","redirectUrl":"https://c.yoco.com/checkout/x","status":"created"}"""),
                _ => new HttpResponseMessage(HttpStatusCode.NoContent),
            };
            return factory.WithWebHostBuilder(builder =>
                builder.ConfigureTestServices(services =>
                {
                    services.AddHttpClient<YocoGateway>().ConfigurePrimaryHttpMessageHandler(() => _yoco);
                    services.RemoveAll<IEmailSender>();
                    services.AddSingleton<IEmailSender>(_emails);
                }));
        }

        private SilvanoCommerceDbContext Db(Guid? storeId = null)
        {
            var tenant = new TenantContext();
            if (storeId is not null) tenant.SetStore(storeId.Value);
            return new SilvanoCommerceDbContext(
                new DbContextOptionsBuilder<SilvanoCommerceDbContext>().UseNpgsql(factory.ConnectionString).Options, tenant);
        }

        private async Task<(Guid StoreId, Guid VariantId)> StoreAsync()
        {
            await SeedLock.WaitAsync();
            try
            {
                if (_store is not null) return _store.Value;

                var storeId = Guid.NewGuid();
                await using var db = Db(storeId);
                var hasher = new Pbkdf2PasswordHasher();
                db.Stores.Add(new Store { Id = storeId, Slug = Slug, Name = "Yoco Store", Status = StoreStatus.Active });
                var category = new Category { Id = Guid.NewGuid(), Name = "Caps", IsActive = true };
                var product = new Product { Id = Guid.NewGuid(), Name = "Cap", Category = category, BasePrice = 250m, IsActive = true };
                var variant = new ProductVariant { Id = Guid.NewGuid(), Product = product, Sku = "CAP-BLU", Price = 250m, IsActive = true };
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

        private static Task<HttpResponseMessage> ConnectYocoAsync(HttpClient owner) =>
            owner.PutAsJsonAsync("/api/store-payments/yoco", new { secretKey = "sk_test_9f8e7d6c5b4a" });

        private static Task<HttpResponseMessage> ConnectPayFastAsync(HttpClient owner) =>
            owner.PutAsJsonAsync("/api/store-payments/payfast", new { merchantId = "10012345", merchantKey = "a1b2c3d4e5f6g", passphrase = "test-passphrase" });

        private async Task<(OrderDto Order, string CheckoutId)> PlaceYocoOrderAsync(WebApplicationFactory<Program> app, string shopperEmail, int quantity = 1)
        {
            var (storeId, variantId) = await StoreAsync();
            var owner = await SignedInAsync(app, OwnerEmail);
            Assert.Equal(HttpStatusCode.OK, (await ConnectPayFastAsync(owner)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await ConnectYocoAsync(owner)).StatusCode);

            var response = await ForStore(app).PostAsJsonAsync("/api/orders",
                new CreateOrderRequest("Sipho Shopper", shopperEmail, [new CreateOrderItemRequest(variantId, quantity)], "082 123 4567",
                    PaymentProvider: "Yoco"));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var order = (await response.Content.ReadFromJsonAsync<OrderDto>())!;
            await using var db = Db(storeId);
            var checkoutId = (await db.Orders.SingleAsync(o => o.Id == order.Id)).PaymentCheckoutId!;
            return (order, checkoutId);
        }

        /// <summary>A Yoco webhook for a checkout, signed with the store's webhook secret. Yoco sends no X-Store header.</summary>
        private static Task<HttpResponseMessage> PostWebhookAsync(
            WebApplicationFactory<Program> app, string checkoutId, decimal amount, string type = "payment.succeeded", string secret = WebhookSecret)
        {
            var body = System.Text.Json.JsonSerializer.Serialize(new
            {
                id = $"evt_{Guid.NewGuid():N}",
                type,
                payload = new { id = $"p_{Guid.NewGuid():N}", amount = (long)(amount * 100), currency = "ZAR", status = "succeeded", mode = "test", metadata = new { checkoutId } },
            });
            var id = $"msg_{Guid.NewGuid():N}";
            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
            var signature = YocoGateway.Sign(Convert.FromBase64String(secret["whsec_".Length..]), id, timestamp, body);

            var client = app.CreateClient();
            client.DefaultRequestHeaders.Remove("X-Store");
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/payment-notifications/yoco")
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            };
            request.Headers.Add("webhook-id", id);
            request.Headers.Add("webhook-timestamp", timestamp);
            request.Headers.Add("webhook-signature", $"v1,{signature}");
            return client.SendAsync(request);
        }

        private static async Task<OrderPaymentDto> PaymentOfAsync(WebApplicationFactory<Program> app, Guid orderId) =>
            (await ForStore(app).GetFromJsonAsync<OrderPaymentDto>($"/api/payments/orders/{orderId}"))!;

        [Fact]
        public async Task TheShopperPaysWithYoco_AndASignedWebhookMarksTheOrderPaid()
        {
            var app = App();
            var shopper = $"yoco-{Guid.NewGuid():N}"[..16] + "@example.com";

            var (order, checkoutId) = await PlaceYocoOrderAsync(app, shopper);

            var methods = await ForStore(app).GetFromJsonAsync<List<PaymentMethodOptionDto>>("/api/payments/methods");
            // Both offered (their order is the order they were first connected, checked in the unit tests).
            Assert.Equal(["PayFast", "Yoco"], methods!.Select(m => m.Provider).Order());
            Assert.Contains(_yoco.Requests, r => r.Path == "/api/webhooks"
                && r.Body.Contains("http://localhost:5172/api/payment-notifications/yoco"));
            Assert.Equal("AwaitingPayment", order.PaymentStatus);
            Assert.Equal("redirect", order.Payment!.Method);
            Assert.Equal("https://c.yoco.com/checkout/x", order.Payment.ActionUrl);
            Assert.StartsWith("ch_", checkoutId);

            var response = await PostWebhookAsync(app, checkoutId, order.TotalAmount);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(new OrderPaymentDto(order.Id, "Paid", "Pending"), await PaymentOfAsync(app, order.Id));
            for (var i = 0; i < 50 && _emails.To(shopper).Count == 0; i++) await Task.Delay(100);
            Assert.Contains("Paid with Yoco", Assert.Single(_emails.To(shopper)).TextBody);
        }

        [Fact]
        public async Task AForgedOrUnderpaidWebhook_ChangesNothing()
        {
            var app = App();
            var (order, checkoutId) = await PlaceYocoOrderAsync(app, "forged-yoco@example.com");

            Assert.Equal(HttpStatusCode.OK, (await PostWebhookAsync(app, checkoutId, order.TotalAmount, secret: "whsec_Z3Vlc3NlZC1zZWNyZXQ=")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await PostWebhookAsync(app, checkoutId, 1.00m)).StatusCode);

            Assert.Equal("AwaitingPayment", (await PaymentOfAsync(app, order.Id)).PaymentStatus);
        }

        [Fact]
        public async Task WhenYocoCantStartThePayment_TheShopperIsToldToTryAgain_AndTheStockIsGivenBack()
        {
            var app = App();
            var (storeId, variantId) = await StoreAsync();
            var owner = await SignedInAsync(app, OwnerEmail);
            await ConnectYocoAsync(owner);
            int Stock() { using var db = Db(storeId); return db.Inventories.Single(i => i.ProductVariantId == variantId).Quantity; }
            var before = Stock();
            _yoco.Respond = _ => YocoGatewayTests.FakeYoco.Json(HttpStatusCode.ServiceUnavailable, "{}");

            var response = await ForStore(app).PostAsJsonAsync("/api/orders",
                new CreateOrderRequest("Sipho Shopper", "down@example.com", [new CreateOrderItemRequest(variantId, 2)], "082 123 4567",
                    PaymentProvider: "Yoco"));

            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.Contains("try again", await response.Content.ReadAsStringAsync());
            Assert.Equal(before, Stock());
        }

        [Fact]
        public async Task OnlyTheOwnerConnectsGateways_AndDisconnectingYocoDeletesItsWebhook()
        {
            var app = App();
            await StoreAsync();
            var staff = await SignedInAsync(app, StaffEmail);
            Assert.Equal(HttpStatusCode.Forbidden, (await ConnectYocoAsync(staff)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await staff.DeleteAsync("/api/store-payments/yoco")).StatusCode);
            var owner = await SignedInAsync(app, OwnerEmail);
            Assert.Equal(HttpStatusCode.NotFound, (await owner.PutAsJsonAsync("/api/store-payments/somepay", new { key = "x" })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync("/api/store-payments/yoco", new { secretKey = "sk_live_abc" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await ConnectYocoAsync(owner)).StatusCode);

            var settings = await owner.GetFromJsonAsync<PaymentSettingsDto>("/api/store-payments");
            var yoco = Assert.Single(settings!.Connections, c => c.Provider == "Yoco");
            Assert.Equal("5b4a", yoco.Settings["keyEnding"]);
            var raw = await (await owner.GetAsync("/api/store-payments")).Content.ReadAsStringAsync();
            Assert.DoesNotContain("sk_test_9f8e7d6c5b4a", raw);
            Assert.DoesNotContain(WebhookSecret, raw);

            Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync("/api/store-payments/yoco")).StatusCode);

            Assert.Contains(_yoco.Requests, r => r.Method == HttpMethod.Delete && r.Path.StartsWith("/api/webhooks/wh_"));
            var methods = await ForStore(app).GetFromJsonAsync<List<PaymentMethodOptionDto>>("/api/payments/methods");
            Assert.DoesNotContain(methods!, m => m.Provider == "Yoco");
        }
    }
}
