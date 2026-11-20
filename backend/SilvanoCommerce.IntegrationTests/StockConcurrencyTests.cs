using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Auth;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Domain.Entities;
using SilvanoCommerce.Infrastructure.Persistence;
using SilvanoCommerce.Infrastructure.Tenancy;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    /// <summary>
    /// Shoppers and admins changing the same stock at the same moment, over HTTP on real Postgres (Inventory's xmin row
    /// version): the last unit is sold once, a burst sells exactly what's there, a lost race undoes the whole order,
    /// reopening two cancelled orders for the last unit reopens one, and an order released twice gives stock back once.
    /// Each test has its own store, so the requests only race each other.
    /// </summary>
    [Collection("Postgres")]
    public class StockConcurrencyTests(PostgresWebApplicationFactory factory)
    {
        private const string Password = "Stock-Race-Pass-123!";

        private SilvanoCommerceDbContext Db(Guid storeId)
        {
            var tenant = new TenantContext();
            tenant.SetStore(storeId);
            return new SilvanoCommerceDbContext(
                new DbContextOptionsBuilder<SilvanoCommerceDbContext>().UseNpgsql(factory.ConnectionString).Options, tenant);
        }

        private sealed record Shop(Guid StoreId, string Slug, string OwnerEmail, List<Guid> VariantIds);

        /// <summary>A store with an owner and one product whose variants have the given stock.</summary>
        private async Task<Shop> ShopAsync(params int[] stock)
        {
            var storeId = Guid.NewGuid();
            var slug = $"stock-race-{storeId:N}"[..30];
            var owner = $"owner@{slug}.test";
            var variantIds = new List<Guid>();
            await using var db = Db(storeId);
            db.Stores.Add(new Store { Id = storeId, Slug = slug, Name = "Stock Race", Status = StoreStatus.Active });
            db.Users.Add(new User { Id = Guid.NewGuid(), Email = owner, PasswordHash = new Pbkdf2PasswordHasher().Hash(Password), Role = UserRole.Owner });
            var category = new Category { Id = Guid.NewGuid(), Name = "Tickets", IsActive = true };
            var product = new Product { Id = Guid.NewGuid(), Name = "General Admission", Category = category, CategoryId = category.Id, BasePrice = 150m, IsActive = true };
            db.AddRange(category, product);
            for (var i = 0; i < stock.Length; i++)
            {
                var variant = new ProductVariant { Id = Guid.NewGuid(), Product = product, ProductId = product.Id, Sku = $"GA-{i}", Size = $"Tier {i}", Price = 150m, IsActive = true };
                db.AddRange(variant, new Inventory { Id = Guid.NewGuid(), ProductVariant = variant, ProductVariantId = variant.Id, Quantity = stock[i] });
                variantIds.Add(variant.Id);
            }
            await db.SaveChangesAsync();
            return new Shop(storeId, slug, owner, variantIds);
        }

        private HttpClient Client(Shop shop)
        {
            var client = factory.CreateClient();
            client.DefaultRequestHeaders.Remove("X-Store");
            client.DefaultRequestHeaders.Add("X-Store", shop.Slug);
            return client;
        }

        private async Task<HttpClient> OwnerAsync(Shop shop)
        {
            var client = Client(shop);
            var login = await (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(shop.OwnerEmail, Password)))
                .Content.ReadFromJsonAsync<LoginResponse>();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.AccessToken);
            return client;
        }

        private static CreateOrderRequest Order(params (Guid VariantId, int Quantity)[] items) =>
            new("Shopper", $"shopper-{Guid.NewGuid():N}@example.com", items.Select(i => new CreateOrderItemRequest(i.VariantId, i.Quantity)).ToList(), "082 123 4567");

        /// <summary>Sends every request at once (as far as the test host allows) and returns the responses.</summary>
        private static async Task<HttpResponseMessage[]> AllAtOnceAsync(int count, Func<int, Task<HttpResponseMessage>> send)
        {
            using var start = new SemaphoreSlim(0);
            var requests = Enumerable.Range(0, count).Select(async i =>
            {
                await start.WaitAsync();
                return await send(i);
            }).ToList();
            start.Release(count);
            return await Task.WhenAll(requests);
        }

        private async Task<int> StockAsync(Shop shop, Guid variantId)
        {
            await using var db = Db(shop.StoreId);
            return (await db.Inventories.AsNoTracking().SingleAsync(i => i.ProductVariantId == variantId)).Quantity;
        }

        private async Task<int> OrderedAsync(Shop shop, Guid variantId)
        {
            await using var db = Db(shop.StoreId);
            return await db.OrderItems.Where(i => i.ProductVariantId == variantId).SumAsync(i => i.Quantity);
        }

        private static void AssertOnly(HttpResponseMessage[] responses, HttpStatusCode expected, int count)
        {
            var statuses = responses.Select(r => r.StatusCode).ToList();
            Assert.True(statuses.Count(s => s == expected) == count, $"Expected {count} × {expected}, got: {string.Join(", ", statuses)}");
        }

        [Fact]
        public async Task TenShoppersForTheLastUnit_OneGetsIt_TheRestAreToldItJustSoldOut()
        {
            var shop = await ShopAsync(1);
            var variant = shop.VariantIds[0];
            var client = Client(shop);

            var responses = await AllAtOnceAsync(10, _ => client.PostAsJsonAsync("/api/orders", Order((variant, 1))));

            AssertOnly(responses, HttpStatusCode.OK, 1);
            AssertOnly(responses, HttpStatusCode.Conflict, 9);
            foreach (var lost in responses.Where(r => r.StatusCode == HttpStatusCode.Conflict))
            {
                Assert.Equal("Sorry, General Admission (Tier 0) just sold out.", await lost.Content.ReadAsStringAsync());
            }
            Assert.Equal(0, await StockAsync(shop, variant));
            Assert.Equal(1, await OrderedAsync(shop, variant));
        }

        [Fact]
        public async Task ABurstOfShoppers_BuysExactlyWhatIsThere_WithoutFalseSellOuts()
        {
            var shop = await ShopAsync(10);
            var variant = shop.VariantIds[0];
            var client = Client(shop);

            var responses = await AllAtOnceAsync(20, _ => client.PostAsJsonAsync("/api/orders", Order((variant, 1))));

            // Every one of the 10 units sold: a clash with another sale is retried, not reported as sold out.
            AssertOnly(responses, HttpStatusCode.OK, 10);
            AssertOnly(responses, HttpStatusCode.Conflict, 10);
            Assert.Equal(0, await StockAsync(shop, variant));
            Assert.Equal(10, await OrderedAsync(shop, variant));
        }

        [Fact]
        public async Task AnOrderThatLosesOneItem_TakesNoStockAtAll()
        {
            var shop = await ShopAsync(10, 1);
            var (plenty, last) = (shop.VariantIds[0], shop.VariantIds[1]);
            var client = Client(shop);

            // Every order wants a plentiful ticket and the last unit of the other: only one can have both.
            var responses = await AllAtOnceAsync(5, _ => client.PostAsJsonAsync("/api/orders", Order((plenty, 1), (last, 1))));

            AssertOnly(responses, HttpStatusCode.OK, 1);
            AssertOnly(responses, HttpStatusCode.Conflict, 4);
            Assert.Equal(9, await StockAsync(shop, plenty));
            Assert.Equal(0, await StockAsync(shop, last));
            Assert.Equal(1, await OrderedAsync(shop, plenty));
        }

        [Fact]
        public async Task ReopeningTwoCancelledOrdersForTheLastUnit_ReopensOne()
        {
            var shop = await ShopAsync(2);
            var variant = shop.VariantIds[0];
            var owner = await OwnerAsync(shop);
            var shopper = Client(shop);
            var first = await (await shopper.PostAsJsonAsync("/api/orders", Order((variant, 1)))).Content.ReadFromJsonAsync<OrderDto>();
            var second = await (await shopper.PostAsJsonAsync("/api/orders", Order((variant, 1)))).Content.ReadFromJsonAsync<OrderDto>();
            foreach (var order in new[] { first!, second! })
            {
                Assert.Equal(HttpStatusCode.OK, (await owner.PutAsJsonAsync($"/api/orders/{order.Id}/status", new UpdateOrderStatusRequest("Cancelled"))).StatusCode);
            }
            // Both cancelled gives 2 back; a new sale leaves 1 for the two orders being reopened.
            Assert.Equal(HttpStatusCode.OK, (await shopper.PostAsJsonAsync("/api/orders", Order((variant, 1)))).StatusCode);

            var ids = new[] { first!.Id, second!.Id };
            var responses = await AllAtOnceAsync(2, i => owner.PutAsJsonAsync($"/api/orders/{ids[i]}/status", new UpdateOrderStatusRequest("Pending")));

            AssertOnly(responses, HttpStatusCode.OK, 1);
            var refused = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
            Assert.Contains("has 0 left and the order needs 1", await refused.Content.ReadAsStringAsync());
            Assert.Equal(0, await StockAsync(shop, variant));
        }

        // Guards the outcome rather than proving the race: without the row version, two clashing releases both write
        // "3 + 2" and the overwrite happens to hide the double give-back. With it, the loser's retry re-reads the order,
        // finds it already cancelled and changes nothing.
        [Fact]
        public async Task AnOrderReleasedTwiceAtOnce_GivesItsStockBackOnce()
        {
            var shop = await ShopAsync(5);
            var variant = shop.VariantIds[0];
            // An order waiting for payment, holding 2: what the shopper's "cancelled" page and the unpaid-order job both
            // release, possibly at the same moment.
            var orderId = Guid.NewGuid();
            await using (var db = Db(shop.StoreId))
            {
                var customer = new Customer { Id = Guid.NewGuid(), Name = "Payer", Email = "payer@example.com", CreatedAt = DateTime.UtcNow };
                db.Orders.Add(new Order
                {
                    Id = orderId,
                    Customer = customer,
                    CustomerId = customer.Id,
                    Status = OrderStatus.Pending,
                    PaymentStatus = PaymentStatus.AwaitingPayment,
                    PaymentProvider = "PayFast",
                    TotalAmount = 300m,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                    Items = [new OrderItem { Id = Guid.NewGuid(), ProductVariantId = variant, Quantity = 2, UnitPrice = 150m, Subtotal = 300m }],
                });
                (await db.Inventories.SingleAsync(i => i.ProductVariantId == variant)).Quantity = 3;
                await db.SaveChangesAsync();
            }
            var client = Client(shop);

            var responses = await AllAtOnceAsync(4, _ => client.PostAsync($"/api/payments/orders/{orderId}/release", null));

            Assert.All(responses, r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));
            Assert.Equal(5, await StockAsync(shop, variant));
        }

        [Fact]
        public async Task StockCanNeverBeSavedBelowZero()
        {
            var shop = await ShopAsync(1);
            await using var db = Db(shop.StoreId);
            (await db.Inventories.SingleAsync()).Quantity = -1;

            var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Contains("CK_Inventories_Quantity_NotNegative", ex.InnerException?.Message);
        }
    }
}
