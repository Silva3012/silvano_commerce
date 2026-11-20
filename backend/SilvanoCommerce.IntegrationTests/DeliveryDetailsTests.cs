using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Auth;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Application.Settings;
using SilvanoCommerce.Domain.Entities;
using SilvanoCommerce.Infrastructure.Persistence;
using SilvanoCommerce.Infrastructure.Tenancy;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    /// <summary>
    /// Collect or deliver over HTTP on real Postgres: only the owner changes what the store offers, checkout reads it
    /// publicly, a delivery order's address and note survive the round trip (columns on Orders), and a way the store
    /// switched off is refused.
    /// </summary>
    [Collection("Postgres")]
    public class DeliveryDetailsTests(PostgresWebApplicationFactory factory)
    {
        private const string Password = "Delivery-Store-Pass-123!";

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

        private async Task<HttpClient> SignedInAsync(string slug, string email)
        {
            var client = Client(slug);
            var login = await (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, Password)))
                .Content.ReadFromJsonAsync<LoginResponse>();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.AccessToken);
            return client;
        }

        [Fact]
        public async Task OwnersChooseHowOrdersArrive_AndDeliveryOrdersKeepTheirAddress()
        {
            var storeId = Guid.NewGuid();
            var slug = $"delivery-{storeId:N}"[..24];
            var owner = $"owner@{slug}.test";
            var staff = $"staff@{slug}.test";
            var variantId = Guid.NewGuid();
            var hasher = new Pbkdf2PasswordHasher();
            await using (var db = Db(storeId))
            {
                db.Stores.Add(new Store { Id = storeId, Slug = slug, Name = "Delivery Store", Status = StoreStatus.Active });
                db.Users.Add(new User { Id = Guid.NewGuid(), Email = owner, PasswordHash = hasher.Hash(Password), Role = UserRole.Owner });
                db.Users.Add(new User { Id = Guid.NewGuid(), Email = staff, PasswordHash = hasher.Hash(Password), Role = UserRole.Staff });
                var category = new Category { Id = Guid.NewGuid(), Name = "Tops", IsActive = true };
                var product = new Product { Id = Guid.NewGuid(), Name = "Linen Shirt", Category = category, CategoryId = category.Id, BasePrice = 450m, IsActive = true };
                var variant = new ProductVariant { Id = variantId, Product = product, ProductId = product.Id, Sku = "LS-M", Size = "M", Price = 450m, IsActive = true };
                db.AddRange(category, product, variant, new Inventory { Id = Guid.NewGuid(), ProductVariant = variant, ProductVariantId = variantId, Quantity = 10 });
                await db.SaveChangesAsync();
            }
            var shop = Client(slug);
            var ownerClient = await SignedInAsync(slug, owner);
            var staffClient = await SignedInAsync(slug, staff);

            // A store that never chose offers both.
            var initial = await shop.GetFromJsonAsync<StoreSettingsDto>("/api/store-settings");
            Assert.Equal(StoreFulfilmentSettings.Default, initial!.Fulfilment);

            var delivery = new FulfilmentRequest("Delivery",
                new DeliveryAddressDto("12 Jacaranda Street", "Unit 4", "Melville", "Johannesburg", "Gauteng", "2092"), "Pudo locker at Melville Mall");
            var placed = await shop.PostAsJsonAsync("/api/orders",
                new CreateOrderRequest("Thandi", "thandi@example.com", [new CreateOrderItemRequest(variantId, 1)], "082 123 4567", Fulfilment: delivery));
            Assert.Equal(HttpStatusCode.OK, placed.StatusCode);
            var orderId = (await placed.Content.ReadFromJsonAsync<OrderDto>())!.Id;

            // Read back fresh from Postgres through the admin API: the address lives in columns on Orders.
            var saved = await ownerClient.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}");
            Assert.Equal("Delivery", saved!.Fulfilment!.Method);
            Assert.Equal(delivery.Address, saved.Fulfilment.Address);
            Assert.Equal("Pudo locker at Melville Mall", saved.Fulfilment.Note);
            Assert.Equal(450m, saved.TotalAmount); // no delivery fee

            // Only the owner changes what the store offers.
            var onlyCollection = new StoreFulfilmentSettings(true, false, "Collect from our Melville studio, weekdays 9 to 5.", null);
            Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.PutAsJsonAsync("/api/store-settings/fulfilment", onlyCollection)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await shop.PutAsJsonAsync("/api/store-settings/fulfilment", onlyCollection)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await ownerClient.PutAsJsonAsync("/api/store-settings/fulfilment", new StoreFulfilmentSettings(false, false, null, null))).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await ownerClient.PutAsJsonAsync("/api/store-settings/fulfilment", onlyCollection)).StatusCode);
            Assert.Equal(onlyCollection, (await shop.GetFromJsonAsync<StoreSettingsDto>("/api/store-settings"))!.Fulfilment);

            // With delivery switched off, a delivery order is refused and takes no stock; collection still works.
            var refused = await shop.PostAsJsonAsync("/api/orders",
                new CreateOrderRequest("Sipho", "sipho@example.com", [new CreateOrderItemRequest(variantId, 1)], "082 123 4567", Fulfilment: delivery));
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal("This store doesn't deliver. Choose collection.", await refused.Content.ReadAsStringAsync());
            var collected = await shop.PostAsJsonAsync("/api/orders",
                new CreateOrderRequest("Sipho", "sipho@example.com", [new CreateOrderItemRequest(variantId, 1)], "082 123 4567", Fulfilment: new FulfilmentRequest("Collection")));
            Assert.Equal("Collection", (await collected.Content.ReadFromJsonAsync<OrderDto>())!.Fulfilment!.Method);

            await using (var db = Db(storeId))
            {
                Assert.Equal(8, (await db.Inventories.SingleAsync()).Quantity);
                var collectionOrder = await db.Orders.SingleAsync(o => o.FulfilmentMethod == FulfilmentMethod.Collection);
                Assert.Null(collectionOrder.DeliveryAddress);
            }
        }
    }
}
