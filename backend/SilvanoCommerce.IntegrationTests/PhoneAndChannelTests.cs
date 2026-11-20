using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Auth;
using SilvanoCommerce.Application.Customers;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Domain.Entities;
using SilvanoCommerce.Infrastructure.Persistence;
using SilvanoCommerce.Infrastructure.Tenancy;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    /// <summary>
    /// The phone every order needs and the channel its link carried, over HTTP on real Postgres: both saved and read
    /// back, a missing or bad phone refused, the per-channel sales summary for staff only, and the phone on the
    /// customers list.
    /// </summary>
    [Collection("Postgres")]
    public class PhoneAndChannelTests(PostgresWebApplicationFactory factory)
    {
        private const string Password = "Channel-Store-Pass-123!";

        private SilvanoCommerceDbContext Db(Guid storeId)
        {
            var tenant = new TenantContext();
            tenant.SetStore(storeId);
            return new SilvanoCommerceDbContext(
                new DbContextOptionsBuilder<SilvanoCommerceDbContext>().UseNpgsql(factory.ConnectionString).Options, tenant);
        }

        private HttpClient Client(string slug)
        {
            var client = factory.CreateClient();
            client.DefaultRequestHeaders.Remove("X-Store");
            client.DefaultRequestHeaders.Add("X-Store", slug);
            return client;
        }

        [Fact]
        public async Task OrdersKeepTheirPhoneAndChannel_AndStaffSeeSalesPerChannel()
        {
            var storeId = Guid.NewGuid();
            var slug = $"channel-{storeId:N}"[..24];
            var staff = $"staff@{slug}.test";
            var variantId = Guid.NewGuid();
            await using (var db = Db(storeId))
            {
                db.Stores.Add(new Store { Id = storeId, Slug = slug, Name = "Channel Store", Status = StoreStatus.Active });
                db.Users.Add(new User { Id = Guid.NewGuid(), Email = staff, PasswordHash = new Pbkdf2PasswordHasher().Hash(Password), Role = UserRole.Staff });
                var category = new Category { Id = Guid.NewGuid(), Name = "Tops", IsActive = true };
                var product = new Product { Id = Guid.NewGuid(), Name = "Linen Shirt", Category = category, CategoryId = category.Id, BasePrice = 450m, IsActive = true };
                var variant = new ProductVariant { Id = variantId, Product = product, ProductId = product.Id, Sku = "LS-M", Size = "M", Price = 450m, IsActive = true };
                db.AddRange(category, product, variant, new Inventory { Id = Guid.NewGuid(), ProductVariant = variant, ProductVariantId = variantId, Quantity = 10 });
                await db.SaveChangesAsync();
            }
            var shop = Client(slug);
            CreateOrderRequest Order(string? phone, string? channel) =>
                new("Thandi", "thandi@example.com", [new CreateOrderItemRequest(variantId, 1)], phone, Channel: channel);

            // A phone is required, and must look like one. Nothing is taken for a refused order.
            var missing = await shop.PostAsJsonAsync("/api/orders", Order(null, "whatsapp"));
            Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
            var bad = await shop.PostAsJsonAsync("/api/orders", Order("12345", "whatsapp"));
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
            Assert.Equal(PhoneNumbers.Invalid, await bad.Content.ReadAsStringAsync());

            var placed = await shop.PostAsJsonAsync("/api/orders", Order("082 123 4567", "WhatsApp"));
            Assert.Equal(HttpStatusCode.OK, placed.StatusCode);
            var order = (await placed.Content.ReadFromJsonAsync<OrderDto>())!;
            Assert.Equal("+27821234567", order.CustomerPhone);
            Assert.Equal("WhatsApp", order.Channel);
            Assert.Equal(HttpStatusCode.OK, (await shop.PostAsJsonAsync("/api/orders", Order("0715550000", "newsletter"))).StatusCode);

            // Read back from Postgres through the admin API.
            Assert.Equal(HttpStatusCode.Unauthorized, (await shop.GetAsync("/api/orders/sales-summary")).StatusCode);
            var admin = Client(slug);
            var login = await (await admin.PostAsJsonAsync("/api/auth/login", new LoginRequest(staff, Password))).Content.ReadFromJsonAsync<LoginResponse>();
            admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.AccessToken);

            var saved = await admin.GetFromJsonAsync<OrderDto>($"/api/orders/{order.Id}");
            Assert.Equal("+27821234567", saved!.CustomerPhone);
            Assert.Equal("WhatsApp", saved.Channel);

            var summary = await admin.GetFromJsonAsync<SalesSummaryDto>("/api/orders/sales-summary");
            Assert.Equal(2, summary!.TotalOrders);
            Assert.Equal(1, summary.OrdersByChannel["WhatsApp"]);
            Assert.Equal(1, summary.OrdersByChannel["Other"]);
            Assert.Equal(450m, summary.RevenueByChannel["WhatsApp"]);

            // The customer keeps the latest number they gave.
            var customers = await admin.GetFromJsonAsync<List<CustomerSummaryDto>>("/api/customers");
            Assert.Equal("+27715550000", Assert.Single(customers!).Phone);
        }
    }
}
