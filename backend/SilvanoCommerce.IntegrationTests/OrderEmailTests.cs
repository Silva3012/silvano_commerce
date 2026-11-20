using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Application.Products;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    /// <summary>Order emails go through the real background queue; the order never depends on them.</summary>
    [Collection("Postgres")]
    public class OrderEmailTests(PostgresWebApplicationFactory factory)
    {
        private class BrokenEmailSender : IEmailSender
        {
            public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default) =>
                throw new EmailUnavailableException("Email could not be sent.");
        }

        /// <summary>Never finishes on its own: stands in for a provider that has stopped responding.</summary>
        private class HangingEmailSender : IEmailSender
        {
            public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default) =>
                Task.Delay(Timeout.Infinite, cancellationToken);
        }

        private WebApplicationFactory<Program> App(IEmailSender sender) => factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton(sender);
            }));

        private static async Task<HttpResponseMessage> PlaceOrderAsync(HttpClient client, string email)
        {
            var products = await client.GetFromJsonAsync<List<ProductDto>>("/api/products");
            var product = products!.Single(p => p.Name == "Body Wave Bundle");
            var detail = await client.GetFromJsonAsync<ProductDetailDto>($"/api/products/{product.Id}");
            var variant = detail!.Variants.Single(v => v.Sku == "BW-18");
            return await client.PostAsJsonAsync("/api/orders",
                new CreateOrderRequest("Email Tester", email, [new CreateOrderItemRequest(variant.Id, 1)], "082 123 4567"));
        }

        private static async Task<List<EmailMessage>> WaitForAsync(StoreOnboardingTests.CapturingEmailSender sender, string to, int count)
        {
            for (var i = 0; i < 50 && sender.To(to).Count < count; i++)
            {
                await Task.Delay(100);
            }
            return sender.To(to);
        }

        [Fact]
        public async Task PlacingAnOrder_SendsTheShopperAConfirmation_AndTheOwnerAnAlert()
        {
            var emails = new StoreOnboardingTests.CapturingEmailSender();
            var shopper = $"orders-{Guid.NewGuid():N}"[..20] + "@example.com";

            var response = await PlaceOrderAsync(App(emails).CreateClient(), shopper);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var order = await response.Content.ReadFromJsonAsync<OrderDto>();

            var confirmation = Assert.Single(await WaitForAsync(emails, shopper, 1));
            Assert.Contains(order!.Id.ToString()[..8], confirmation.Subject);
            // "Track your order" opens the order's status page, keyed, no sign-in.
            Assert.Contains($"Track your order: http://localhost:3000/s/silvano/orders/{order.Id}?key=", confirmation.TextBody);

            var alert = (await WaitForAsync(emails, "admin@silvano.local", 1))
                .Single(m => m.TextBody.Contains(order.Id.ToString()));
            Assert.Contains($"http://localhost:3000/s/silvano/admin/orders/{order.Id}", alert.TextBody);
        }

        [Fact]
        public async Task ABrokenEmailProvider_DoesNotFailTheOrder()
        {
            var response = await PlaceOrderAsync(App(new BrokenEmailSender()).CreateClient(), "broken-email@example.com");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task AHangingEmailProvider_DoesNotSlowTheOrderDown()
        {
            var client = App(new HangingEmailSender()).CreateClient();
            await client.GetAsync("/api/products"); // warm the host up so only the order is timed

            var timer = Stopwatch.StartNew();
            var response = await PlaceOrderAsync(client, "hanging-email@example.com");
            timer.Stop();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(timer.Elapsed < TimeSpan.FromSeconds(5), $"Order took {timer.Elapsed.TotalSeconds:F1}s");
        }
    }
}
