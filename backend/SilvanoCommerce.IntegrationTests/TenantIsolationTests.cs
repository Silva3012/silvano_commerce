using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SilvanoCommerce.Application.Ai;
using SilvanoCommerce.Application.Auth;
using SilvanoCommerce.Application.Inventories;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Application.Products;
using SilvanoCommerce.Domain.Entities;
using SilvanoCommerce.Infrastructure.Persistence;
using SilvanoCommerce.Infrastructure.Tenancy;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    /// <summary>
    /// Proves two stores on one database can't see or touch each other's data. A second store is
    /// added next to the seeded default one, deliberately reusing a SKU and the admin email the
    /// default store already has (both are unique per store, not globally).
    /// </summary>
    [Collection("Postgres")]
    public class TenantIsolationTests(PostgresWebApplicationFactory factory)
    {
        private const string OtherSlug = "other-store";
        private const string OtherAdminEmail = "admin@silvano.local";
        private const string OtherAdminPassword = "Other-Store-Pass-456!";
        private const string OtherProductName = "Other Store Only Product";

        private static readonly SemaphoreSlim SeedLock = new(1, 1);
        private static OtherStore? _other;

        private record OtherStore(Guid StoreId, Guid ProductId, Guid VariantId, Guid OrderId);

        private async Task<OtherStore> OtherStoreAsync()
        {
            await SeedLock.WaitAsync();
            try
            {
                if (_other is not null) return _other;

                var tenant = new TenantContext();
                var storeId = Guid.NewGuid();
                tenant.SetStore(storeId);
                var options = new DbContextOptionsBuilder<SilvanoCommerceDbContext>()
                    .UseNpgsql(factory.ConnectionString).Options;
                await using var db = new SilvanoCommerceDbContext(options, tenant);

                db.Stores.Add(new Store { Id = storeId, Slug = OtherSlug, Name = "Other Store", Status = StoreStatus.Active });
                var category = new Category { Id = Guid.NewGuid(), Name = "Other Category", IsActive = true };
                var product = new Product { Id = Guid.NewGuid(), Name = OtherProductName, Category = category, BasePrice = 99m };
                var variant = new ProductVariant { Id = Guid.NewGuid(), Product = product, Sku = "SB-14", Price = 99m };
                var customer = new Customer { Id = Guid.NewGuid(), Name = "Other Customer", Email = "other@example.com" };
                var order = new Order { Id = Guid.NewGuid(), Customer = customer, TotalAmount = 99m };
                db.AddRange(category, product, variant, customer, order);
                db.Inventories.Add(new Inventory { Id = Guid.NewGuid(), ProductVariant = variant, Quantity = 3 });
                db.OrderItems.Add(new OrderItem { Id = Guid.NewGuid(), Order = order, ProductVariant = variant, Quantity = 1, UnitPrice = 99m, Subtotal = 99m });
                db.Users.Add(new User
                {
                    Id = Guid.NewGuid(),
                    Email = OtherAdminEmail,
                    PasswordHash = new Pbkdf2PasswordHasher().Hash(OtherAdminPassword),
                    Role = UserRole.Owner,
                });
                await db.SaveChangesAsync();

                return _other = new OtherStore(storeId, product.Id, variant.Id, order.Id);
            }
            finally
            {
                SeedLock.Release();
            }
        }

        private HttpClient ClientFor(string slug, WebApplicationFactoryClientSource? source = null)
        {
            var client = (source?.Create() ?? factory.CreateClient());
            client.DefaultRequestHeaders.Remove("X-Store");
            client.DefaultRequestHeaders.Add("X-Store", slug);
            return client;
        }

        private static async Task SignInAsync(HttpClient client, string email, string password)
        {
            var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.AccessToken);
        }

        [Fact]
        public async Task ProductList_OnlyShowsTheRequestedStoresProducts()
        {
            await OtherStoreAsync();

            var defaultProducts = await ClientFor("silvano").GetFromJsonAsync<List<ProductDto>>("/api/products");
            var otherProducts = await ClientFor(OtherSlug).GetFromJsonAsync<List<ProductDto>>("/api/products");

            Assert.DoesNotContain(defaultProducts!, p => p.Name == OtherProductName);
            var only = Assert.Single(otherProducts!);
            Assert.Equal(OtherProductName, only.Name);
        }

        [Fact]
        public async Task ProductDetail_FromAnotherStore_IsNotFound()
        {
            var other = await OtherStoreAsync();

            var response = await ClientFor("silvano").GetAsync($"/api/products/{other.ProductId}");

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task Admin_CannotUpdateOrDeactivateAnotherStoresProduct()
        {
            var other = await OtherStoreAsync();
            var client = ClientFor("silvano");
            await SignInAsync(client, "admin@silvano.local", "ChangeMe-Dev-123!");
            var someCategory = (await client.GetFromJsonAsync<List<ProductDto>>("/api/products"))!.First().CategoryId;

            var update = await client.PutAsJsonAsync($"/api/products/{other.ProductId}",
                new UpdateProductRequest("Hijacked", null, someCategory, 1m));
            var deactivate = await client.DeleteAsync($"/api/products/{other.ProductId}");
            var status = await client.PutAsJsonAsync($"/api/orders/{other.OrderId}/status",
                new UpdateOrderStatusRequest("Cancelled"));

            Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, deactivate.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, status.StatusCode);
            var stillThere = await ClientFor(OtherSlug).GetFromJsonAsync<ProductDetailDto>($"/api/products/{other.ProductId}");
            Assert.Equal(OtherProductName, stillThere!.Name);
        }

        [Fact]
        public async Task Admin_OrdersAndInventory_OnlyIncludeTheirOwnStore()
        {
            var other = await OtherStoreAsync();
            var client = ClientFor("silvano");
            await SignInAsync(client, "admin@silvano.local", "ChangeMe-Dev-123!");

            var orders = await client.GetFromJsonAsync<List<OrderDto>>("/api/orders");
            var inventory = await client.GetFromJsonAsync<List<InventoryDto>>("/api/inventory");

            Assert.DoesNotContain(orders!, o => o.Id == other.OrderId);
            Assert.DoesNotContain(inventory!, i => i.ProductVariantId == other.VariantId);
            Assert.NotEmpty(orders!);
            Assert.NotEmpty(inventory!);
        }

        [Fact]
        public async Task Token_FromOneStore_IsRejectedOnAnother()
        {
            await OtherStoreAsync();
            var client = ClientFor("silvano");
            await SignInAsync(client, "admin@silvano.local", "ChangeMe-Dev-123!");

            client.DefaultRequestHeaders.Remove("X-Store");
            client.DefaultRequestHeaders.Add("X-Store", OtherSlug);
            var response = await client.GetAsync("/api/orders");

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task SameEmail_SignsIntoEachStoreWithThatStoresOwnPassword()
        {
            await OtherStoreAsync();

            var wrongStore = await ClientFor(OtherSlug).PostAsJsonAsync("/api/auth/login",
                new LoginRequest(OtherAdminEmail, "ChangeMe-Dev-123!"));
            var rightStore = await ClientFor(OtherSlug).PostAsJsonAsync("/api/auth/login",
                new LoginRequest(OtherAdminEmail, OtherAdminPassword));

            Assert.Equal(HttpStatusCode.Unauthorized, wrongStore.StatusCode);
            Assert.Equal(HttpStatusCode.OK, rightStore.StatusCode);
        }

        [Fact]
        public async Task UnknownStore_IsNotFound_AndMissingHeader_IsBadRequest()
        {
            var unknown = await ClientFor("no-such-store").GetAsync("/api/products");
            var noHeader = factory.CreateClient();
            noHeader.DefaultRequestHeaders.Remove("X-Store");
            var missing = await noHeader.GetAsync("/api/products");

            Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        }

        [Fact]
        public async Task NewProduct_IsStampedWithTheRequestsStore()
        {
            var other = await OtherStoreAsync();
            var client = ClientFor(OtherSlug);
            await SignInAsync(client, OtherAdminEmail, OtherAdminPassword);
            var categoryId = (await ClientFor(OtherSlug).GetFromJsonAsync<ProductDetailDto>($"/api/products/{other.ProductId}"))!.CategoryId;

            var response = await client.PostAsJsonAsync("/api/products",
                new CreateProductRequest("Stamped Product", null, categoryId, 10m));
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var created = await response.Content.ReadFromJsonAsync<ProductDto>();

            var options = new DbContextOptionsBuilder<SilvanoCommerceDbContext>()
                .UseNpgsql(factory.ConnectionString).Options;
            await using var db = new SilvanoCommerceDbContext(options, new TenantContext());
            var row = await db.Products.IgnoreQueryFilters().SingleAsync(p => p.Id == created!.Id);
            Assert.Equal(other.StoreId, row.StoreId);
        }

        private class InventoryToolProvider : IAiProvider
        {
            public Task<string> GenerateStructuredOutputAsync(
                string systemPrompt, string userMessage, string jsonSchema, CancellationToken cancellationToken = default)
                => throw new NotImplementedException();

            public async Task<string> RunToolConversationAsync(
                string systemPrompt, string userMessage, List<AiToolDefinition> tools,
                Func<string, string, CancellationToken, Task<string>> executeToolAsync, CancellationToken cancellationToken = default)
                => await executeToolAsync("get_inventory", "{}", cancellationToken);
        }

        [Fact]
        public async Task AdminAssistantTools_OnlySeeTheCurrentStore()
        {
            await OtherStoreAsync();
            var source = new WebApplicationFactoryClientSource(factory.WithWebHostBuilder(builder =>
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IAiProvider>();
                    services.AddSingleton<IAiProvider, InventoryToolProvider>();
                })).CreateClient);
            var client = ClientFor(OtherSlug, source);
            await SignInAsync(client, OtherAdminEmail, OtherAdminPassword);

            var response = await client.PostAsJsonAsync("/api/ai/admin-assistant",
                new AiAdminAssistantRequest("What's in stock?"));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var result = await response.Content.ReadFromJsonAsync<AiAdminAssistantResponseDto>();
            Assert.Contains(OtherProductName, result!.Answer);
            Assert.DoesNotContain("Straight Bundle", result.Answer);
        }

        private record WebApplicationFactoryClientSource(Func<HttpClient> Create);
    }
}
