using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Auth;
using SilvanoCommerce.Application.Customers;
using SilvanoCommerce.Application.Drops;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Application.Products;
using SilvanoCommerce.Application.Settings;
using SilvanoCommerce.Application.StorePolicies;
using SilvanoCommerce.Application.Videos;
using SilvanoCommerce.Domain.Entities;
using SilvanoCommerce.Infrastructure.Persistence;
using SilvanoCommerce.Infrastructure.Tenancy;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    /// <summary>
    /// Storefront videos and the homepage layout over HTTP on real Postgres: who may change them, that each store only
    /// ever sees its own videos, and that the layout's text[] column round-trips. Uses two stores of its own.
    /// </summary>
    [Collection("Postgres")]
    public class StoreVideoTests(PostgresWebApplicationFactory factory)
    {
        private const string SlugA = "video-store-a";
        private const string SlugB = "video-store-b";
        private const string OwnerA = "owner@video-store-a.test";
        private const string StaffA = "staff@video-store-a.test";
        private const string CustomerA = "fan@video-store-a.test";
        private const string OwnerB = "owner@video-store-b.test";
        private const string Password = "Video-Store-Pass-123!";

        private static readonly SemaphoreSlim SeedLock = new(1, 1);
        private static Guid? _productA;

        private SilvanoCommerceDbContext Db(Guid storeId)
        {
            var tenant = new TenantContext();
            tenant.SetStore(storeId);
            return new SilvanoCommerceDbContext(
                new DbContextOptionsBuilder<SilvanoCommerceDbContext>().UseNpgsql(factory.ConnectionString).Options, tenant);
        }

        /// <summary>Store A (owner, staff, a customer account and one product) and store B (owner). Returns store A's product.</summary>
        private async Task<Guid> StoresAsync()
        {
            await SeedLock.WaitAsync();
            try
            {
                if (_productA is not null) return _productA.Value;

                var hasher = new Pbkdf2PasswordHasher();
                var storeA = Guid.NewGuid();
                var storeB = Guid.NewGuid();
                var productId = Guid.NewGuid();

                await using (var db = Db(storeA))
                {
                    db.Stores.Add(new Store { Id = storeA, Slug = SlugA, Name = "Video Store A", Status = StoreStatus.Active });
                    var category = new Category { Id = Guid.NewGuid(), Name = "Tickets", IsActive = true };
                    db.AddRange(category, new Product { Id = productId, Name = "VIP Ticket", Category = category, BasePrice = 450m, IsActive = true });
                    db.Users.Add(new User { Id = Guid.NewGuid(), Email = OwnerA, PasswordHash = hasher.Hash(Password), Role = UserRole.Owner });
                    db.Users.Add(new User { Id = Guid.NewGuid(), Email = StaffA, PasswordHash = hasher.Hash(Password), Role = UserRole.Staff });
                    db.Customers.Add(new Customer { Id = Guid.NewGuid(), Name = "A Fan", Email = CustomerA, PasswordHash = hasher.Hash(Password), EmailVerifiedAt = DateTime.UtcNow });
                    await db.SaveChangesAsync();
                }
                await using (var db = Db(storeB))
                {
                    db.Stores.Add(new Store { Id = storeB, Slug = SlugB, Name = "Video Store B", Status = StoreStatus.Active });
                    db.Users.Add(new User { Id = Guid.NewGuid(), Email = OwnerB, PasswordHash = hasher.Hash(Password), Role = UserRole.Owner });
                    await db.SaveChangesAsync();
                }

                _productA = productId;
                return productId;
            }
            finally
            {
                SeedLock.Release();
            }
        }

        private HttpClient Client(string slug)
        {
            var client = factory.CreateClient();
            client.DefaultRequestHeaders.Remove("X-Store");
            client.DefaultRequestHeaders.Add("X-Store", slug);
            return client;
        }

        private async Task<HttpClient> SignedInAsync(string slug, string email, string loginPath = "/api/auth/login")
        {
            await StoresAsync();
            var client = Client(slug);
            var response = await client.PostAsJsonAsync(loginPath, new LoginRequest(email, Password));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.AccessToken);
            return client;
        }

        private static async Task<StoreVideoDto> CreateAsync(HttpClient client, string title, string url)
        {
            var response = await client.PostAsJsonAsync("/api/store-videos", new SaveStoreVideoRequest(title, url));
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<StoreVideoDto>())!;
        }

        [Fact]
        public async Task StaffCanManageVideos_AndThePublicListShowsActiveOnesInOrder()
        {
            var staff = await SignedInAsync(SlugA, StaffA);
            var first = await CreateAsync(staff, "Summer Sessions recap", "https://www.youtube.com/watch?v=Aa1Aa1Aa1Aa");
            var second = await CreateAsync(staff, "Live at the beach", "https://youtu.be/Bb2Bb2Bb2Bb");
            var third = await CreateAsync(staff, "Old mix", "https://www.youtube.com/shorts/Cc3Cc3Cc3Cc");
            Assert.Equal("Bb2Bb2Bb2Bb", second.VideoId);

            var update = await staff.PutAsJsonAsync($"/api/store-videos/{first.Id}",
                new SaveStoreVideoRequest("Summer Sessions 2026 recap", "https://youtu.be/Aa1Aa1Aa1Aa"));
            Assert.Equal(HttpStatusCode.OK, update.StatusCode);

            var reorder = await staff.PutAsJsonAsync("/api/store-videos/order", new ReorderStoreVideosRequest([second.Id, first.Id, third.Id]));
            Assert.Equal(HttpStatusCode.OK, reorder.StatusCode);

            Assert.Equal(HttpStatusCode.NoContent, (await staff.PostAsync($"/api/store-videos/{third.Id}/deactivate", null)).StatusCode);

            var publicList = await Client(SlugA).GetFromJsonAsync<List<StoreVideoDto>>("/api/store-videos?includeInactive=true");
            Assert.Equal(["Live at the beach", "Summer Sessions 2026 recap"], publicList!.Select(v => v.Title));

            var adminList = await staff.GetFromJsonAsync<List<StoreVideoDto>>("/api/store-videos?includeInactive=true");
            Assert.Equal(3, adminList!.Count);

            Assert.Equal(HttpStatusCode.NoContent, (await staff.PostAsync($"/api/store-videos/{third.Id}/reactivate", null)).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await staff.DeleteAsync($"/api/store-videos/{third.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await staff.DeleteAsync($"/api/store-videos/{third.Id}")).StatusCode);

            Assert.Equal(HttpStatusCode.NoContent, (await staff.DeleteAsync($"/api/store-videos/{first.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await staff.DeleteAsync($"/api/store-videos/{second.Id}")).StatusCode);
        }

        [Fact]
        public async Task InvalidUrl_IsA400_WithAMessage()
        {
            var owner = await SignedInAsync(SlugA, OwnerA);

            var response = await owner.PostAsJsonAsync("/api/store-videos",
                new SaveStoreVideoRequest("Mix", "<iframe src=\"https://www.youtube.com/embed/Aa1Aa1Aa1Aa\"></iframe>"));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains("YouTube", await response.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task ChangingVideos_NeedsAStoreAdmin()
        {
            await StoresAsync();
            var body = new SaveStoreVideoRequest("Mix", "https://youtu.be/Aa1Aa1Aa1Aa");

            Assert.Equal(HttpStatusCode.Unauthorized, (await Client(SlugA).PostAsJsonAsync("/api/store-videos", body)).StatusCode);

            var customer = await SignedInAsync(SlugA, CustomerA, "/api/account/login");
            Assert.Equal(HttpStatusCode.Forbidden, (await customer.PostAsJsonAsync("/api/store-videos", body)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await customer.DeleteAsync($"/api/store-videos/{Guid.NewGuid()}")).StatusCode);
        }

        [Fact]
        public async Task AStoreNeverSeesOrChangesAnotherStoresVideos()
        {
            var ownerA = await SignedInAsync(SlugA, OwnerA);
            var ownerB = await SignedInAsync(SlugB, OwnerB);
            var videoA = await CreateAsync(ownerA, "Store A only", "https://youtu.be/Dd4Dd4Dd4Dd");

            var listB = await ownerB.GetFromJsonAsync<List<StoreVideoDto>>("/api/store-videos?includeInactive=true");
            Assert.DoesNotContain(listB!, v => v.Id == videoA.Id);

            Assert.Equal(HttpStatusCode.NotFound, (await ownerB.PutAsJsonAsync($"/api/store-videos/{videoA.Id}",
                new SaveStoreVideoRequest("Hijacked", "https://youtu.be/Ee5Ee5Ee5Ee"))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await ownerB.PostAsync($"/api/store-videos/{videoA.Id}/deactivate", null)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await ownerB.DeleteAsync($"/api/store-videos/{videoA.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await ownerB.PutAsJsonAsync("/api/store-videos/order", new ReorderStoreVideosRequest([videoA.Id]))).StatusCode);

            // Store A's video is untouched.
            var listA = await Client(SlugA).GetFromJsonAsync<List<StoreVideoDto>>("/api/store-videos");
            Assert.Contains(listA!, v => v.Id == videoA.Id && v.Title == "Store A only");
            Assert.Equal(HttpStatusCode.NoContent, (await ownerA.DeleteAsync($"/api/store-videos/{videoA.Id}")).StatusCode);
        }

        [Fact]
        public async Task HomepageLayout_IsOwnerOnly_RoundTripsOnPostgres_AndChecksTheSpotlightAndHeroProductsStore()
        {
            var productA = await StoresAsync();
            var staff = await SignedInAsync(SlugA, StaffA);
            var ownerA = await SignedInAsync(SlugA, OwnerA);
            var ownerB = await SignedInAsync(SlugB, OwnerB);
            var layout = new UpdateHomepageRequest(["hero", "videos", "spotlight", "shelves"], productA, productA, "Events");

            Assert.Equal(HttpStatusCode.Forbidden, (await staff.PutAsJsonAsync("/api/store-settings/homepage", layout)).StatusCode);
            // Store B can't spotlight store A's product, or use its photo as the hero.
            Assert.Equal(HttpStatusCode.BadRequest, (await ownerB.PutAsJsonAsync("/api/store-settings/homepage", layout)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await ownerB.PutAsJsonAsync("/api/store-settings/homepage",
                new UpdateHomepageRequest(["hero"], null, productA))).StatusCode);

            Assert.Equal(HttpStatusCode.OK, (await ownerA.PutAsJsonAsync("/api/store-settings/homepage", layout)).StatusCode);

            var settingsA = await Client(SlugA).GetFromJsonAsync<StoreSettingsDto>("/api/store-settings");
            Assert.Equal(["hero", "videos", "spotlight", "shelves"], settingsA!.HomepageSections);
            Assert.Equal("Events", settingsA.DropsLabel);
            Assert.Equal(productA, settingsA.SpotlightProductId);
            Assert.Equal(productA, settingsA.HeroProductId);

            // Store B never chose a layout: it keeps the original homepage.
            var settingsB = await Client(SlugB).GetFromJsonAsync<StoreSettingsDto>("/api/store-settings");
            Assert.Equal(["hero", "categories", "featured"], settingsB!.HomepageSections);
            Assert.Null(settingsB.SpotlightProductId);
            Assert.Null(settingsB.HeroProductId);
        }

        [Fact]
        public async Task ContactDetails_AreOwnerOnly_PublicToRead_AndKeptPerStore()
        {
            await StoresAsync();
            var staff = await SignedInAsync(SlugA, StaffA);
            var ownerA = await SignedInAsync(SlugA, OwnerA);
            var contact = new StoreContactDetails(Email: "hello@store-a.test", WhatsApp: "+27 82 123 4567", InstagramUrl: "instagram.com/store-a");

            Assert.Equal(HttpStatusCode.Unauthorized, (await Client(SlugA).PutAsJsonAsync("/api/store-settings/contact", contact)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await staff.PutAsJsonAsync("/api/store-settings/contact", contact)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await ownerA.PutAsJsonAsync("/api/store-settings/contact",
                new StoreContactDetails(InstagramUrl: "javascript:alert(1)"))).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await ownerA.PutAsJsonAsync("/api/store-settings/contact", contact)).StatusCode);

            // Anyone can read them (the footer shows them); the link comes back as https.
            var settingsA = await Client(SlugA).GetFromJsonAsync<StoreSettingsDto>("/api/store-settings");
            Assert.Equal("hello@store-a.test", settingsA!.Contact.Email);
            Assert.Equal("+27 82 123 4567", settingsA.Contact.WhatsApp);
            Assert.Equal("https://instagram.com/store-a", settingsA.Contact.InstagramUrl);

            var settingsB = await Client(SlugB).GetFromJsonAsync<StoreSettingsDto>("/api/store-settings");
            Assert.Null(settingsB!.Contact.Email);

            Assert.Equal(HttpStatusCode.OK, (await ownerA.PutAsJsonAsync("/api/store-settings/contact", StoreContactDetails.Empty)).StatusCode);
        }

        [Fact]
        public async Task Customers_StaffAndOwnerSeeThem_ConsentIsRecordedAtCheckout_AndOnlyTheOwnerExportsTheList()
        {
            var productA = await StoresAsync();
            var staff = await SignedInAsync(SlugA, StaffA);
            var ownerA = await SignedInAsync(SlugA, OwnerA);
            var ownerB = await SignedInAsync(SlugB, OwnerB);
            var customer = await SignedInAsync(SlugA, CustomerA, "/api/account/login");

            // A variant with stock to order.
            var sku = $"CUST-{Guid.NewGuid():N}"[..20];
            var variantResponse = await ownerA.PostAsJsonAsync($"/api/products/{productA}/variants",
                new CreateVariantRequest(sku, null, null, null, 450m));
            Assert.Equal(HttpStatusCode.Created, variantResponse.StatusCode);
            var variant = (await variantResponse.Content.ReadFromJsonAsync<ProductVariantDto>())!;
            Assert.Equal(HttpStatusCode.OK, (await ownerA.PutAsJsonAsync($"/api/inventory/{variant.Id}", new { quantity = 50 })).StatusCode);

            // A guest ticks the box at checkout; another doesn't.
            var consenting = $"consent-{Guid.NewGuid():N}"[..20] + "@example.com";
            var notConsenting = $"no-consent-{Guid.NewGuid():N}"[..23] + "@example.com";
            foreach (var (email, consent) in new[] { (consenting, true), (notConsenting, false) })
            {
                var order = await Client(SlugA).PostAsJsonAsync("/api/orders",
                    new CreateOrderRequest("Guest Buyer", email, [new CreateOrderItemRequest(variant.Id, 1)], "082 123 4567", consent));
                Assert.Equal(HttpStatusCode.OK, order.StatusCode);
            }

            // Staff and the owner see the store's customers; customers and other stores don't.
            Assert.Equal(HttpStatusCode.Unauthorized, (await Client(SlugA).GetAsync("/api/customers")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/customers")).StatusCode);
            var list = (await staff.GetFromJsonAsync<List<CustomerSummaryDto>>("/api/customers"))!;
            var guest = list.Single(c => c.Email == consenting);
            Assert.NotNull(guest.MarketingConsentAt);
            Assert.Equal(450m, guest.TotalSpent);
            Assert.Null(list.Single(c => c.Email == notConsenting).MarketingConsentAt);
            Assert.DoesNotContain((await ownerB.GetFromJsonAsync<List<CustomerSummaryDto>>("/api/customers"))!, c => c.Email == consenting);
            Assert.Equal(HttpStatusCode.NotFound, (await ownerB.GetAsync($"/api/customers/{guest.Id}")).StatusCode);

            var detail = await staff.GetFromJsonAsync<CustomerDetailDto>($"/api/customers/{guest.Id}");
            Assert.Single(detail!.Orders);

            // The marketing list: owner only, consenting customers only.
            Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync("/api/customers/marketing-list")).StatusCode);
            var export = await ownerA.GetAsync("/api/customers/marketing-list");
            Assert.Equal(HttpStatusCode.OK, export.StatusCode);
            Assert.Equal("text/csv", export.Content.Headers.ContentType!.MediaType);
            var csv = await export.Content.ReadAsStringAsync();
            Assert.Contains(consenting, csv);
            Assert.DoesNotContain(notConsenting, csv);

            // A signed-in customer gives, then withdraws, consent from their account.
            Assert.Equal(HttpStatusCode.NoContent, (await customer.PutAsJsonAsync("/api/account/marketing-consent", new MarketingConsentRequest(true))).StatusCode);
            Assert.True((await customer.GetFromJsonAsync<CustomerProfileDto>("/api/account/me"))!.MarketingConsent);
            Assert.Equal(HttpStatusCode.NoContent, (await customer.PutAsJsonAsync("/api/account/marketing-consent", new MarketingConsentRequest(false))).StatusCode);
            Assert.False((await customer.GetFromJsonAsync<CustomerProfileDto>("/api/account/me"))!.MarketingConsent);
            var withdrawn = (await ownerA.GetFromJsonAsync<List<CustomerSummaryDto>>("/api/customers"))!.Single(c => c.Email == CustomerA);
            Assert.Null(withdrawn.MarketingConsentAt);
            Assert.NotNull(withdrawn.MarketingConsentWithdrawnAt);
        }

        [Fact]
        public async Task Drops_GroupProducts_ListTheirBuyers_AreKeptPerStore_AndDeletingOneKeepsItsProducts()
        {
            await StoresAsync();
            var staff = await SignedInAsync(SlugA, StaffA);
            var ownerA = await SignedInAsync(SlugA, OwnerA);
            var ownerB = await SignedInAsync(SlugB, OwnerB);
            var customer = await SignedInAsync(SlugA, CustomerA, "/api/account/login");

            // A product of its own, with stock, so other tests' products are untouched.
            var categories = (await ownerA.GetFromJsonAsync<List<SilvanoCommerce.Application.Categories.CategoryDto>>("/api/categories"))!;
            var productResponse = await ownerA.PostAsJsonAsync("/api/products",
                new CreateProductRequest("Summer Sessions GA", null, categories[0].Id, 200m));
            Assert.Equal(HttpStatusCode.Created, productResponse.StatusCode);
            var product = (await productResponse.Content.ReadFromJsonAsync<ProductDto>())!;
            var variant = (await (await ownerA.PostAsJsonAsync($"/api/products/{product.Id}/variants",
                new CreateVariantRequest($"DROP-{Guid.NewGuid():N}"[..20], null, null, null, 200m))).Content.ReadFromJsonAsync<ProductVariantDto>())!;
            Assert.Equal(HttpStatusCode.OK, (await ownerA.PutAsJsonAsync($"/api/inventory/{variant.Id}", new { quantity = 50 })).StatusCode);

            // Staff create the drop (the time round-trips as UTC) and put the product in it; customers can't.
            var startsAt = new DateTime(2026, 12, 12, 18, 0, 0, DateTimeKind.Utc);
            Assert.Equal(HttpStatusCode.Forbidden, (await customer.PostAsJsonAsync("/api/drops", new SaveDropRequest("Nope", null, null, null))).StatusCode);
            var created = await staff.PostAsJsonAsync("/api/drops", new SaveDropRequest("Summer Sessions", "Open-air", startsAt, "Cape Town"));
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            var drop = (await created.Content.ReadFromJsonAsync<DropDto>())!;
            Assert.Equal(HttpStatusCode.NoContent, (await staff.PutAsJsonAsync($"/api/drops/{drop.Id}/products", new SetDropProductsRequest([product.Id]))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await staff.PostAsJsonAsync("/api/drops", new SaveDropRequest(" ", null, null, null))).StatusCode);

            // The storefront: the drop page is public, and the product's page names its drop.
            var publicDrop = (await Client(SlugA).GetFromJsonAsync<DropDetailDto>($"/api/drops/{drop.Id}"))!;
            Assert.Equal(startsAt, publicDrop.Drop.StartsAt!.Value.ToUniversalTime());
            Assert.Equal(["Summer Sessions GA"], publicDrop.Products.Select(p => p.Name));
            var productPage = (await Client(SlugA).GetFromJsonAsync<ProductDetailDto>($"/api/products/{product.Id}"))!;
            Assert.Equal("Summer Sessions", productPage.Drop!.Name);
            // The public list shows drops with something on sale; an empty one only shows to admins asking for all.
            var empty = (await (await staff.PostAsJsonAsync("/api/drops", new SaveDropRequest("Nothing yet", null, null, null))).Content.ReadFromJsonAsync<DropDto>())!;
            var publicList = (await Client(SlugA).GetFromJsonAsync<List<DropDto>>("/api/drops?includeInactive=true"))!;
            Assert.Equal(1, publicList.Single(d => d.Id == drop.Id).ProductCount);
            Assert.DoesNotContain(publicList, d => d.Id == empty.Id);
            Assert.Contains((await staff.GetFromJsonAsync<List<DropDto>>("/api/drops?includeInactive=true"))!, d => d.Id == empty.Id);
            Assert.DoesNotContain((await staff.GetFromJsonAsync<List<DropDto>>("/api/drops"))!, d => d.Id == empty.Id);

            // Two buyers, one agrees to marketing.
            var consenting = $"drop-yes-{Guid.NewGuid():N}"[..20] + "@example.com";
            var notConsenting = $"drop-no-{Guid.NewGuid():N}"[..20] + "@example.com";
            foreach (var (email, consent) in new[] { (consenting, true), (notConsenting, false) })
            {
                var order = await Client(SlugA).PostAsJsonAsync("/api/orders",
                    new CreateOrderRequest("Drop Buyer", email, [new CreateOrderItemRequest(variant.Id, 2)], "082 123 4567", consent));
                Assert.Equal(HttpStatusCode.OK, order.StatusCode);
            }

            var buyers = (await staff.GetFromJsonAsync<List<DropBuyerDto>>($"/api/drops/{drop.Id}/buyers"))!;
            Assert.Equal(2, buyers.Count);
            Assert.Equal(400m, buyers.Single(b => b.Email == consenting).Spent);
            Assert.NotNull(buyers.Single(b => b.Email == consenting).MarketingConsentAt);

            // The drop's marketing list: owner only, consenting buyers only.
            Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync($"/api/drops/{drop.Id}/buyers/marketing-list")).StatusCode);
            var csv = await (await ownerA.GetAsync($"/api/drops/{drop.Id}/buyers/marketing-list")).Content.ReadAsStringAsync();
            Assert.Contains(consenting, csv);
            Assert.DoesNotContain(notConsenting, csv);

            // Another store sees none of it.
            Assert.DoesNotContain((await ownerB.GetFromJsonAsync<List<DropDto>>("/api/drops?includeInactive=true"))!, d => d.Id == drop.Id);
            Assert.DoesNotContain((await Client(SlugB).GetFromJsonAsync<List<DropDto>>("/api/drops"))!, d => d.Id == drop.Id);
            Assert.Equal(HttpStatusCode.NotFound, (await Client(SlugB).GetAsync($"/api/drops/{drop.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await ownerB.GetAsync($"/api/drops/{drop.Id}/buyers")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await ownerB.DeleteAsync($"/api/drops/{drop.Id}")).StatusCode);

            // Deleting the drop keeps the product (now ungrouped) and the orders.
            Assert.Equal(HttpStatusCode.NoContent, (await staff.DeleteAsync($"/api/drops/{drop.Id}")).StatusCode);
            var after = (await Client(SlugA).GetFromJsonAsync<ProductDetailDto>($"/api/products/{product.Id}"))!;
            Assert.Null(after.Drop);
            Assert.Contains((await staff.GetFromJsonAsync<List<CustomerSummaryDto>>("/api/customers"))!, c => c.Email == consenting);
        }

        [Fact]
        public async Task Policies_AreOwnerOnlyToPublish_PublicToRead_AndKeptPerStore()
        {
            await StoresAsync();
            var staff = await SignedInAsync(SlugA, StaffA);
            var ownerA = await SignedInAsync(SlugA, OwnerA);
            var publicA = Client(SlugA);
            var policy = new SaveStorePolicyRequest("## Returns\nWithin 7 days.");

            Assert.Equal(HttpStatusCode.Unauthorized, (await publicA.PutAsJsonAsync("/api/store-policies/returns", policy)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await staff.PutAsJsonAsync("/api/store-policies/returns", policy)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync("/api/store-policies/returns/template")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await ownerA.PutAsJsonAsync("/api/store-policies/cookies", policy)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await ownerA.PutAsJsonAsync("/api/store-policies/returns", new SaveStorePolicyRequest(" "))).StatusCode);

            // Not published yet: nothing to show.
            Assert.Equal(HttpStatusCode.NotFound, (await publicA.GetAsync("/api/store-policies/returns")).StatusCode);
            var template = await ownerA.GetFromJsonAsync<StorePolicyTemplate>("/api/store-policies/returns/template");
            Assert.Contains("Video Store A", template!.Body);
            Assert.Equal(HttpStatusCode.NotFound, (await publicA.GetAsync("/api/store-policies/returns")).StatusCode);

            Assert.Equal(HttpStatusCode.OK, (await ownerA.PutAsJsonAsync("/api/store-policies/returns", policy)).StatusCode);
            var published = await publicA.GetFromJsonAsync<StorePolicyDto>("/api/store-policies/returns");
            Assert.Equal("## Returns\nWithin 7 days.", published!.Body);
            Assert.Contains(await publicA.GetFromJsonAsync<List<StorePolicySummary>>("/api/store-policies") ?? [], p => p.Kind == "returns");

            // Store B has none of store A's policies.
            Assert.Equal(HttpStatusCode.NotFound, (await Client(SlugB).GetAsync("/api/store-policies/returns")).StatusCode);
            Assert.Empty((await Client(SlugB).GetFromJsonAsync<List<StorePolicySummary>>("/api/store-policies"))!);

            Assert.Equal(HttpStatusCode.NoContent, (await ownerA.DeleteAsync("/api/store-policies/returns")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await publicA.GetAsync("/api/store-policies/returns")).StatusCode);
        }
    }
}
