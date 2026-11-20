using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SilvanoCommerce.Application.Auth;
using SilvanoCommerce.Application.Customers;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Application.Products;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    /// <summary>Shopper accounts end to end on real Postgres, following the emailed links.</summary>
    [Collection("Postgres")]
    public class CustomerAccountTests(PostgresWebApplicationFactory factory)
    {
        private readonly StoreOnboardingTests.CapturingEmailSender _email = new();
        private WebApplicationFactory<Program>? _app;

        private WebApplicationFactory<Program> App => _app ??= factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(_email);
            }));

        private HttpClient Client(string? bearer = null)
        {
            var client = App.CreateClient(); // X-Store: silvano (the seeded demo store)
            if (bearer is not null) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
            return client;
        }

        private static string NewEmail() => $"shopper-{Guid.NewGuid():N}"[..20] + "@example.com";

        private async Task<OrderDto> PlaceGuestOrderAsync(string email)
        {
            var client = Client();
            var products = await client.GetFromJsonAsync<List<ProductDto>>("/api/products");
            var bodyWave = products!.Single(p => p.Name == "Body Wave Bundle");
            var detail = await client.GetFromJsonAsync<ProductDetailDto>($"/api/products/{bodyWave.Id}");
            var variant = detail!.Variants.Single(v => v.Sku == "BW-14");

            var response = await client.PostAsJsonAsync("/api/orders",
                new CreateOrderRequest("Guest Shopper", email, [new CreateOrderItemRequest(variant.Id, 1)], "082 123 4567"));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<OrderDto>())!;
        }

        private async Task<string> CreateAccountAsync(string email, string password = "customer-pw-1")
        {
            Assert.Equal(HttpStatusCode.Accepted,
                (await Client().PostAsJsonAsync("/api/account/register", new CustomerRegistrationRequest("Guest Shopper", email))).StatusCode);
            var setPassword = await Client().PostAsJsonAsync("/api/account/set-password", new { token = _email.LinkToken(email), password });
            Assert.Equal(HttpStatusCode.OK, setPassword.StatusCode);
            return (await setPassword.Content.ReadFromJsonAsync<LoginResponse>())!.AccessToken;
        }

        [Fact]
        public async Task GuestOrders_ShowUpInTheAccount_OnlyAfterTheEmailLinkIsUsed()
        {
            var email = NewEmail();
            var guestOrder = await PlaceGuestOrderAsync(email);

            await Client().PostAsJsonAsync("/api/account/register", new CustomerRegistrationRequest("Guest Shopper", email));
            Assert.Contains("/s/silvano/account/set-password?token=", _email.To(email).Last().TextBody);
            // Registering alone opens nothing: there's no password until the link is used.
            Assert.Equal(HttpStatusCode.Unauthorized,
                (await Client().PostAsJsonAsync("/api/account/login", new LoginRequest(email, "a-guessed-password"))).StatusCode);

            var setPassword = await Client().PostAsJsonAsync("/api/account/set-password", new { token = _email.LinkToken(email), password = "customer-pw-1" });
            var token = (await setPassword.Content.ReadFromJsonAsync<LoginResponse>())!.AccessToken;

            var orders = await Client(token).GetFromJsonAsync<List<OrderDto>>("/api/account/orders");
            var order = Assert.Single(orders!);
            Assert.Equal(guestOrder.Id, order.Id);
            var me = await Client(token).GetFromJsonAsync<CustomerProfileDto>("/api/account/me");
            Assert.Equal(email, me!.Email);
            Assert.Equal(HttpStatusCode.OK,
                (await Client().PostAsJsonAsync("/api/account/login", new LoginRequest(email, "customer-pw-1"))).StatusCode);
        }

        [Fact]
        public async Task OrderHistory_OnlyIncludesTheCustomersOwnOrders()
        {
            var mine = NewEmail();
            var someoneElse = NewEmail();
            await PlaceGuestOrderAsync(someoneElse);
            var myOrder = await PlaceGuestOrderAsync(mine);
            var token = await CreateAccountAsync(mine);

            var orders = await Client(token).GetFromJsonAsync<List<OrderDto>>("/api/account/orders");

            Assert.Equal([myOrder.Id], orders!.Select(o => o.Id));
        }

        [Fact]
        public async Task CustomerToken_CannotReachStaffEndpoints()
        {
            var token = await CreateAccountAsync(NewEmail());
            var customer = Client(token);

            Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/orders")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/inventory")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/team")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/auth/me")).StatusCode);
            // Public endpoints don't treat a shopper as staff either.
            var withInactive = await customer.GetFromJsonAsync<List<ProductDto>>("/api/products?includeInactive=true");
            var publicList = await Client().GetFromJsonAsync<List<ProductDto>>("/api/products");
            Assert.Equal(publicList!.Count, withInactive!.Count);
        }

        [Fact]
        public async Task StaffToken_CannotReadACustomersAccount()
        {
            var login = await Client().PostAsJsonAsync("/api/auth/login", new LoginRequest("admin@silvano.local", "ChangeMe-Dev-123!"));
            var staffToken = (await login.Content.ReadFromJsonAsync<LoginResponse>())!.AccessToken;

            Assert.Equal(HttpStatusCode.Forbidden, (await Client(staffToken).GetAsync("/api/account/orders")).StatusCode);
        }

        [Fact]
        public async Task CustomerToken_IsRejectedOnAnotherStore()
        {
            var token = await CreateAccountAsync(NewEmail());
            var elsewhere = Client(token);
            elsewhere.DefaultRequestHeaders.Remove("X-Store");
            elsewhere.DefaultRequestHeaders.Add("X-Store", "no-such-store");

            // Unknown stores are 404 before the token is even considered; a real other store is 403
            // (covered for staff tokens in TenantIsolationTests - same middleware check).
            Assert.Equal(HttpStatusCode.NotFound, (await elsewhere.GetAsync("/api/account/me")).StatusCode);
        }

        [Fact]
        public async Task ForgotPassword_ResetsThroughTheEmailedLink()
        {
            var email = NewEmail();
            await CreateAccountAsync(email);

            Assert.Equal(HttpStatusCode.Accepted,
                (await Client().PostAsJsonAsync("/api/account/forgot-password", new { email })).StatusCode);
            var reset = await Client().PostAsJsonAsync("/api/account/reset-password", new { token = _email.LinkToken(email), password = "customer-pw-2" });

            Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
            Assert.Equal(HttpStatusCode.OK,
                (await Client().PostAsJsonAsync("/api/account/login", new LoginRequest(email, "customer-pw-2"))).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized,
                (await Client().PostAsJsonAsync("/api/account/login", new LoginRequest(email, "customer-pw-1"))).StatusCode);
        }
    }
}
