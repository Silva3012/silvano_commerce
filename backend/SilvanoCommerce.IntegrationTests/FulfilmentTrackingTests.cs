using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SilvanoCommerce.Application.Auth;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Domain.Entities;
using SilvanoCommerce.Infrastructure.Persistence;
using SilvanoCommerce.Infrastructure.Tenancy;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    /// <summary>
    /// Fulfilment over HTTP on real Postgres, with the real outbox worker sending: staff move an order on (customers and
    /// anonymous callers can't), the shopper's "on its way" email arrives with a working status page link (real Data
    /// Protection key), the page answers without signing in, and the key opens nothing at another store.
    /// </summary>
    [Collection("Postgres")]
    public class FulfilmentTrackingTests(PostgresWebApplicationFactory factory)
    {
        private const string Password = "Fulfilment-Pass-123!";

        private readonly StoreOnboardingTests.CapturingEmailSender _emails = new();
        private WebApplicationFactory<Program>? _app;

        private WebApplicationFactory<Program> App => _app ??= factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(_emails);
            }));

        private SilvanoCommerceDbContext Db(Guid storeId)
        {
            var tenant = new TenantContext();
            tenant.SetStore(storeId);
            return new SilvanoCommerceDbContext(
                new DbContextOptionsBuilder<SilvanoCommerceDbContext>().UseNpgsql(factory.ConnectionString).Options, tenant);
        }

        private HttpClient Client(string slug)
        {
            var client = App.CreateClient();
            client.DefaultRequestHeaders.Remove("X-Store");
            client.DefaultRequestHeaders.Add("X-Store", slug);
            return client;
        }

        private async Task<HttpClient> SignedInAsync(string slug, string email, string path = "/api/auth/login")
        {
            var client = Client(slug);
            var response = await client.PostAsJsonAsync(path, new LoginRequest(email, Password));
            Assert.True(response.IsSuccessStatusCode, $"{path} as {email}: {(int)response.StatusCode}");
            var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.AccessToken);
            return client;
        }

        /// <summary>A store with a staff member, a customer account and one product; returns its slug and the variant.</summary>
        private async Task<(string Slug, Guid VariantId, string Staff, string Customer)> StoreAsync(string name)
        {
            var storeId = Guid.NewGuid();
            var slug = $"{name}-{storeId:N}"[..24];
            var staff = $"staff@{slug}.test";
            var customer = $"buyer@{slug}.test";
            var variantId = Guid.NewGuid();
            var hasher = new Pbkdf2PasswordHasher();
            await using var db = Db(storeId);
            db.Stores.Add(new Store { Id = storeId, Slug = slug, Name = "Fulfilment Store", Status = StoreStatus.Active });
            db.Users.Add(new User { Id = Guid.NewGuid(), Email = staff, PasswordHash = hasher.Hash(Password), Role = UserRole.Staff });
            db.Customers.Add(new Customer { Id = Guid.NewGuid(), Name = "Buyer", Email = customer, PasswordHash = hasher.Hash(Password), EmailVerifiedAt = DateTime.UtcNow });
            var category = new Category { Id = Guid.NewGuid(), Name = "Tops", IsActive = true };
            var product = new Product { Id = Guid.NewGuid(), Name = "Linen Shirt", Category = category, CategoryId = category.Id, BasePrice = 450m, IsActive = true };
            var variant = new ProductVariant { Id = variantId, Product = product, ProductId = product.Id, Sku = "LS-M", Size = "M", Price = 450m, IsActive = true };
            db.AddRange(category, product, variant, new Inventory { Id = Guid.NewGuid(), ProductVariant = variant, ProductVariantId = variantId, Quantity = 10 });
            await db.SaveChangesAsync();
            return (slug, variantId, staff, customer);
        }

        private async Task<EmailMessage> WaitForAsync(string to, string subjectEnd)
        {
            for (var i = 0; i < 50; i++)
            {
                var match = _emails.To(to).FirstOrDefault(m => m.Subject.EndsWith(subjectEnd));
                if (match is not null) return match;
                await Task.Delay(100);
            }
            throw new Xunit.Sdk.XunitException($"No '…{subjectEnd}' email reached {to}.");
        }

        [Fact]
        public async Task StaffShipAnOrder_TheShopperGetsATrackingLink_ThatOpensForTheirStoreOnly()
        {
            var a = await StoreAsync("ship-a");
            var b = await StoreAsync("ship-b");
            var shop = Client(a.Slug);
            var shopper = $"thandi-{Guid.NewGuid():N}@example.com";
            var placed = await shop.PostAsJsonAsync("/api/orders", new CreateOrderRequest("Thandi Mokoena", shopper,
                [new CreateOrderItemRequest(a.VariantId, 1)], "082 123 4567",
                Fulfilment: new FulfilmentRequest("Delivery", new DeliveryAddressDto("12 Jacaranda Street", null, "Melville", "Johannesburg", "Gauteng", "2092"))));
            var order = (await placed.Content.ReadFromJsonAsync<OrderDto>())!;
            Assert.Equal("Unfulfilled", order.FulfilmentStatus);

            // Only the store's own people move an order on.
            var ship = new UpdateFulfilmentRequest("Shipped", "TCG123456", "https://track.courier.example/TCG123456");
            var url = $"/api/orders/{order.Id}/fulfilment";
            Assert.Equal(HttpStatusCode.Unauthorized, (await shop.PutAsJsonAsync(url, ship)).StatusCode);
            var customer = await SignedInAsync(a.Slug, a.Customer, "/api/account/login");
            Assert.Equal(HttpStatusCode.Forbidden, (await customer.PutAsJsonAsync(url, ship)).StatusCode);
            var staff = await SignedInAsync(a.Slug, a.Staff);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await staff.PutAsJsonAsync(url, new UpdateFulfilmentRequest("ReadyForCollection"))).StatusCode);
            var shipped = await staff.PutAsJsonAsync(url, ship);
            Assert.Equal(HttpStatusCode.OK, shipped.StatusCode);
            Assert.Equal("Shipped", (await shipped.Content.ReadFromJsonAsync<OrderDto>())!.FulfilmentStatus);

            // The email goes out through the real outbox worker, with a real (Data Protection) status page key.
            var email = await WaitForAsync(shopper, "is on its way");
            Assert.Contains("Tracking number: TCG123456", email.TextBody);
            var key = Uri.UnescapeDataString(email.TextBody.Split("?key=")[1].Split(['\r', '\n'], 2)[0]);

            // The status page needs no sign-in, and shows tracking but not the street.
            var page = await shop.GetFromJsonAsync<ShopperOrderDto>($"/api/order-status?key={Uri.EscapeDataString(key)}");
            Assert.Equal(order.Id, page!.Id);
            Assert.Equal("On its way", page.FulfilmentLabel);
            Assert.Equal("TCG123456", page.TrackingNumber);
            Assert.Equal("Melville, Johannesburg, Gauteng 2092", page.DeliveryArea);
            Assert.DoesNotContain("Jacaranda", await (await shop.GetAsync($"/api/order-status?key={Uri.EscapeDataString(key)}")).Content.ReadAsStringAsync());

            // The same key asked of another store, or an edited key, opens nothing.
            Assert.Equal(HttpStatusCode.NotFound, (await Client(b.Slug).GetAsync($"/api/order-status?key={Uri.EscapeDataString(key)}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await shop.GetAsync($"/api/order-status?key={Uri.EscapeDataString(key[..^2] + "AA")}")).StatusCode);

            // Delivered: the page updates, and no further email is sent.
            Assert.Equal(HttpStatusCode.OK, (await staff.PutAsJsonAsync(url, new UpdateFulfilmentRequest("Delivered"))).StatusCode);
            var delivered = await shop.GetFromJsonAsync<ShopperOrderDto>($"/api/order-status?key={Uri.EscapeDataString(key)}");
            Assert.Equal("Delivered", delivered!.FulfilmentLabel);
            await Task.Delay(500);
            Assert.Single(_emails.To(shopper), m => m.Subject.Contains("on its way"));
            Assert.DoesNotContain(_emails.To(shopper), m => m.Subject.Contains("delivered", StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public async Task ACustomersOwnOrders_CarryAStatusKeyThatOpensTheirPage()
        {
            var a = await StoreAsync("keys-a");
            var shop = Client(a.Slug);
            Assert.Equal(HttpStatusCode.OK, (await shop.PostAsJsonAsync("/api/orders",
                new CreateOrderRequest("Buyer", a.Customer, [new CreateOrderItemRequest(a.VariantId, 1)], "082 123 4567"))).StatusCode);
            var customer = await SignedInAsync(a.Slug, a.Customer, "/api/account/login");

            var mine = await customer.GetFromJsonAsync<List<OrderDto>>("/api/account/orders");

            var order = Assert.Single(mine!);
            Assert.False(string.IsNullOrEmpty(order.StatusKey));
            var page = await shop.GetFromJsonAsync<ShopperOrderDto>($"/api/order-status?key={Uri.EscapeDataString(order.StatusKey!)}");
            Assert.Equal(order.Id, page!.Id);
            Assert.Equal("Being prepared", page.FulfilmentLabel);
        }
    }
}
