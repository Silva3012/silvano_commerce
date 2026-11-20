using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SilvanoCommerce.Api.Marketing;
using SilvanoCommerce.Application.Auth;
using SilvanoCommerce.Application.Categories;
using SilvanoCommerce.Application.Customers;
using SilvanoCommerce.Application.Drops;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Marketing;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Application.Products;
using SilvanoCommerce.Domain.Entities;
using SilvanoCommerce.Infrastructure.Persistence;
using SilvanoCommerce.Infrastructure.Tenancy;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    /// <summary>
    /// Marketing emails over HTTP on real Postgres, sent by the real worker into a capturing sender: owner only, test
    /// copies, sending to a drop's buyers, one-click unsubscribe from the email's header (no store header), consent
    /// checked again at send time, each copy sent once even with two rounds at once, and store isolation.
    /// </summary>
    [Collection("Postgres")]
    public class MarketingEmailTests(PostgresWebApplicationFactory factory)
    {
        private const string SlugA = "marketing-store-a";
        private const string SlugB = "marketing-store-b";
        private const string OwnerA = "owner@marketing-store-a.test";
        private const string StaffA = "staff@marketing-store-a.test";
        private const string CustomerA = "fan@marketing-store-a.test";
        private const string OwnerB = "owner@marketing-store-b.test";
        private const string Password = "Marketing-Store-Pass-123!";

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

        private async Task StoresAsync()
        {
            var hasher = new Pbkdf2PasswordHasher();
            var storeA = Guid.NewGuid();
            var storeB = Guid.NewGuid();
            await using (var db = Db(storeA))
            {
                db.Stores.Add(new Store { Id = storeA, Slug = SlugA, Name = "Marketing Store A", Status = StoreStatus.Active });
                db.Users.Add(new User { Id = Guid.NewGuid(), Email = OwnerA, PasswordHash = hasher.Hash(Password), Role = UserRole.Owner });
                db.Users.Add(new User { Id = Guid.NewGuid(), Email = StaffA, PasswordHash = hasher.Hash(Password), Role = UserRole.Staff });
                db.Customers.Add(new Customer { Id = Guid.NewGuid(), Name = "A Fan", Email = CustomerA, PasswordHash = hasher.Hash(Password), EmailVerifiedAt = DateTime.UtcNow });
                await db.SaveChangesAsync();
            }
            await using (var db = Db(storeB))
            {
                db.Stores.Add(new Store { Id = storeB, Slug = SlugB, Name = "Marketing Store B", Status = StoreStatus.Active });
                db.Users.Add(new User { Id = Guid.NewGuid(), Email = OwnerB, PasswordHash = hasher.Hash(Password), Role = UserRole.Owner });
                await db.SaveChangesAsync();
            }
        }

        private HttpClient Client(string? slug)
        {
            var client = App.CreateClient();
            // The factory names the default store on every client; replace it (or, for null, send no store at all).
            client.DefaultRequestHeaders.Remove("X-Store");
            if (slug is not null) client.DefaultRequestHeaders.Add("X-Store", slug);
            return client;
        }

        private async Task<HttpClient> SignedInAsync(string slug, string email, string loginPath = "/api/auth/login")
        {
            var client = Client(slug);
            var response = await client.PostAsJsonAsync(loginPath, new LoginRequest(email, Password));
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{loginPath} as {email}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
            var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.AccessToken);
            return client;
        }

        private static async Task<T> Json<T>(HttpResponseMessage response, HttpStatusCode expected)
        {
            Assert.Equal(expected, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<T>())!;
        }

        private static async Task GuestOrderAsync(HttpClient client, Guid variantId, string email, bool consent) =>
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/orders",
                new CreateOrderRequest("Guest", email, [new CreateOrderItemRequest(variantId, 1)], "082 123 4567", consent))).StatusCode);

        private Task<int> RoundAsync() => App.Services.GetRequiredService<MarketingEmailWorker>().RunOnceAsync();

        [Fact]
        public async Task OwnersEmailConsentingBuyers_ReadersUnsubscribeInOneClick_AndEachCopyIsSentOnce()
        {
            await StoresAsync();
            var owner = await SignedInAsync(SlugA, OwnerA);
            var staff = await SignedInAsync(SlugA, StaffA);
            var customer = await SignedInAsync(SlugA, CustomerA, "/api/account/login");
            var ownerB = await SignedInAsync(SlugB, OwnerB);
            var shop = Client(SlugA);

            // A drop with one ticket, bought by a guest who agreed and one who didn't.
            var category = await Json<CategoryDto>(await owner.PostAsJsonAsync("/api/categories", new { name = "Tickets" }), HttpStatusCode.Created);
            var product = await Json<ProductDto>(await owner.PostAsJsonAsync("/api/products",
                new CreateProductRequest("Summer Sessions GA", null, category.Id, 150m)), HttpStatusCode.Created);
            var variant = await Json<ProductVariantDto>(await owner.PostAsJsonAsync($"/api/products/{product.Id}/variants",
                new CreateVariantRequest($"MKT-{Guid.NewGuid():N}"[..20], null, null, null, 150m)), HttpStatusCode.Created);
            Assert.Equal(HttpStatusCode.OK, (await owner.PutAsJsonAsync($"/api/inventory/{variant.Id}", new { quantity = 50 })).StatusCode);
            var drop = await Json<DropDto>(await owner.PostAsJsonAsync("/api/drops",
                new SaveDropRequest("Summer Sessions", null, null, null)), HttpStatusCode.Created);
            Assert.Equal(HttpStatusCode.NoContent, (await owner.PutAsJsonAsync($"/api/drops/{drop.Id}/products",
                new SetDropProductsRequest([product.Id]))).StatusCode);
            const string Yes = "buyer-yes@marketing-store-a.test";
            const string No = "buyer-no@marketing-store-a.test";
            await GuestOrderAsync(shop, variant.Id, Yes, consent: true);
            await GuestOrderAsync(shop, variant.Id, No, consent: false);

            var toDrop = new SendMarketingEmailRequest("DropBuyers", drop.Id, "See you on Saturday", "Doors open at 8.\n\nBring ID.");

            // Owner only.
            Assert.Equal(HttpStatusCode.Forbidden, (await staff.PostAsJsonAsync("/api/marketing-emails", toDrop)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/marketing-emails")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await shop.GetAsync("/api/marketing-emails")).StatusCode);

            var audience = await owner.GetFromJsonAsync<MarketingAudienceDto>($"/api/marketing-emails/audience?audience=DropBuyers&dropId={drop.Id}");
            Assert.Equal(1, audience!.Count);

            // A test copy goes to the owner straight away and records nothing.
            Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsJsonAsync("/api/marketing-emails/test", toDrop)).StatusCode);
            // (The owner's inbox also has the new-order alerts for the two orders above.)
            Assert.Single(_emails.To(OwnerA), m => m.Subject == "[Test] See you on Saturday");
            Assert.Empty((await owner.GetFromJsonAsync<List<MarketingEmailDto>>("/api/marketing-emails"))!);

            // Sending: recorded for the consenting buyer only, then sent by the worker.
            var first = await Json<MarketingEmailDto>(await owner.PostAsJsonAsync("/api/marketing-emails", toDrop), HttpStatusCode.Created);
            Assert.Equal((1, "Summer Sessions"), (first.Total, first.DropName));
            await RoundAsync();
            // (Both buyers also have their order confirmations; marketing copies are told apart by subject.)
            var copy = Assert.Single(_emails.To(Yes), m => m.Subject == "See you on Saturday");
            Assert.DoesNotContain(_emails.To(No), m => m.Subject == "See you on Saturday");
            Assert.Contains($"http://localhost:3000/s/{SlugA}/drops/{drop.Id}", copy.TextBody);
            Assert.Equal(1, (await owner.GetFromJsonAsync<MarketingEmailDto>($"/api/marketing-emails/{first.Id}"))!.Sent);

            // A second email is queued for all subscribers, then the buyer unsubscribes before it goes out.
            var second = await Json<MarketingEmailDto>(await owner.PostAsJsonAsync("/api/marketing-emails",
                new SendMarketingEmailRequest("AllSubscribers", null, "Winter line-up", "Announcing soon.")), HttpStatusCode.Created);
            Assert.Equal(1, second.Total);

            // The unsubscribe page's link is refused for another store; the one-click address works with no store header.
            var token = copy.TextBody.Split("unsubscribe?token=")[1].Split(['\r', '\n'], 2)[0];
            Assert.Equal(HttpStatusCode.NotFound, (await Client(SlugB).PostAsJsonAsync("/api/unsubscribe", new { token })).StatusCode);
            var info = await shop.GetFromJsonAsync<UnsubscribeInfoDto>($"/api/unsubscribe?token={Uri.EscapeDataString(token)}");
            Assert.Equal(("Marketing Store A", true), (info!.StoreName, info.Subscribed));
            var oneClick = new Uri(copy.Headers!["List-Unsubscribe"].Trim('<', '>'));
            Assert.Equal("List-Unsubscribe=One-Click", copy.Headers["List-Unsubscribe-Post"]);
            var unsubscribed = await Client(null).PostAsync(oneClick.PathAndQuery,
                new FormUrlEncodedContent(new Dictionary<string, string> { ["List-Unsubscribe"] = "One-Click" }));
            Assert.Equal(HttpStatusCode.OK, unsubscribed.StatusCode);
            Assert.Null((await owner.GetFromJsonAsync<List<CustomerSummaryDto>>("/api/customers"))!.Single(c => c.Email == Yes).MarketingConsentAt);

            await RoundAsync();
            Assert.DoesNotContain(_emails.To(Yes), m => m.Subject == "Winter line-up");
            var skipped = await owner.GetFromJsonAsync<MarketingEmailDto>($"/api/marketing-emails/{second.Id}");
            Assert.Equal((0, 1, 0), (skipped!.Sent, skipped.Skipped, skipped.Waiting));

            // Two rounds at once (two API replicas): each person still gets exactly one copy.
            var many = Enumerable.Range(0, 6).Select(i => $"fan{i}@marketing-store-a.test").ToList();
            foreach (var email in many) await GuestOrderAsync(shop, variant.Id, email, consent: true);
            var third = await Json<MarketingEmailDto>(await owner.PostAsJsonAsync("/api/marketing-emails",
                new SendMarketingEmailRequest("AllSubscribers", null, "Last call", "Final tickets.")), HttpStatusCode.Created);
            for (var i = 0; i < 4 && (await owner.GetFromJsonAsync<MarketingEmailDto>($"/api/marketing-emails/{third.Id}"))!.Waiting > 0; i++)
            {
                await Task.WhenAll(RoundAsync(), RoundAsync());
            }
            Assert.All(many, email => Assert.Single(_emails.To(email), m => m.Subject == "Last call"));
            Assert.Equal(6, (await owner.GetFromJsonAsync<MarketingEmailDto>($"/api/marketing-emails/{third.Id}"))!.Sent);

            // Another store sees none of it.
            Assert.Empty((await ownerB.GetFromJsonAsync<List<MarketingEmailDto>>("/api/marketing-emails"))!);
            Assert.Equal(HttpStatusCode.NotFound, (await ownerB.GetAsync($"/api/marketing-emails/{first.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await ownerB.PostAsJsonAsync("/api/marketing-emails", toDrop)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Client(null).PostAsync("/api/unsubscribe/one-click?token=garbage", null)).StatusCode);
        }
    }
}
