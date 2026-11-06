using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SilvanoCommerce.Application.Ai;
using SilvanoCommerce.Application.Auth;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Products;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    /// <summary>
    /// Rate limits and the recommendation cache on the real host. Each test builds its own host, so each
    /// starts with fresh limiter state and its own limits.
    /// </summary>
    [Collection("Postgres")]
    public class AbuseProtectionTests(PostgresWebApplicationFactory factory)
    {
        private const string FrontendKey = "test-frontend-key";

        public class CountingAiProvider : IAiProvider
        {
            private int _structuredCalls;
            public int StructuredCalls => _structuredCalls;

            public Task<string> GenerateStructuredOutputAsync(
                string systemPrompt, string userMessage, string jsonSchema, CancellationToken cancellationToken = default)
            {
                Interlocked.Increment(ref _structuredCalls);
                // Valid for both search (all-null criteria) and recommendations (no ids).
                return Task.FromResult("""{"category":null,"colour":null,"texture":null,"minLength":null,"maxLength":null,"maxPrice":null,"productIds":[]}""");
            }

            public Task<string> RunToolConversationAsync(
                string systemPrompt, string userMessage, List<AiToolDefinition> tools,
                Func<string, string, CancellationToken, Task<string>> executeToolAsync, CancellationToken cancellationToken = default)
                => Task.FromResult("An answer.");
        }

        private WebApplicationFactory<Program> App(Dictionary<string, string> settings, CountingAiProvider? ai = null) =>
            factory.WithWebHostBuilder(builder =>
            {
                builder.UseSetting("Frontend:ProxyKey", FrontendKey);
                foreach (var (key, value) in settings) builder.UseSetting(key, value);
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IEmailSender>();
                    services.AddSingleton<IEmailSender, StoreOnboardingTests.CapturingEmailSender>();
                    services.RemoveAll<IAiProvider>();
                    services.AddSingleton<IAiProvider>(ai ?? new CountingAiProvider());
                });
            });

        /// <summary>A request as the frontend would send it on behalf of a shopper at <paramref name="ip"/>.</summary>
        private static HttpRequestMessage AsShopper(HttpMethod method, string path, string ip, object body, string? key = FrontendKey)
        {
            var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(body) };
            request.Headers.Add("X-Client-IP", ip);
            if (key is not null) request.Headers.Add("X-Frontend-Key", key);
            return request;
        }

        private static async Task<List<HttpStatusCode>> ForgotPasswordFromAsync(HttpClient client, params (string Ip, string? Key)[] callers)
        {
            var statuses = new List<HttpStatusCode>();
            foreach (var (ip, key) in callers)
            {
                var response = await client.SendAsync(AsShopper(HttpMethod.Post, "/api/auth/forgot-password", ip, new { email = "someone@example.com" }, key));
                statuses.Add(response.StatusCode);
            }
            return statuses;
        }

        [Fact]
        public async Task ForwardedIp_WithTheFrontendKey_GivesEachShopperTheirOwnLimit()
        {
            var client = App(new() { ["RateLimiting:EmailSendingPerWindow"] = "2" }).CreateClient();

            var statuses = await ForgotPasswordFromAsync(client,
                ("203.0.113.1", FrontendKey), ("203.0.113.1", FrontendKey), ("203.0.113.1", FrontendKey),
                ("203.0.113.2", FrontendKey));

            Assert.Equal([HttpStatusCode.Accepted, HttpStatusCode.Accepted, HttpStatusCode.TooManyRequests, HttpStatusCode.Accepted], statuses);
        }

        [Fact]
        public async Task ForwardedIp_WithoutTheRightKey_IsIgnored()
        {
            // Claiming a different IP each time doesn't escape the limit without the frontend's key.
            var client = App(new() { ["RateLimiting:EmailSendingPerWindow"] = "2" }).CreateClient();

            var statuses = await ForgotPasswordFromAsync(client,
                ("203.0.113.10", null), ("203.0.113.11", "wrong-key"), ("203.0.113.12", null));

            Assert.Equal([HttpStatusCode.Accepted, HttpStatusCode.Accepted, HttpStatusCode.TooManyRequests], statuses);
        }

        [Fact]
        public async Task AiSearch_IsLimitedPerShopper()
        {
            var client = App(new() { ["RateLimiting:AiSearchPerMinute"] = "2" }).CreateClient();

            var statuses = new List<HttpStatusCode>();
            foreach (var ip in new[] { "198.51.100.1", "198.51.100.1", "198.51.100.1", "198.51.100.2" })
            {
                statuses.Add((await client.SendAsync(AsShopper(HttpMethod.Post, "/api/ai/product-search", ip, new AiProductSearchRequest("bread")))).StatusCode);
            }

            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests, HttpStatusCode.OK], statuses);
        }

        [Fact]
        public async Task AiSearch_HasAPerStoreCeiling_AcrossShoppers()
        {
            var ai = new CountingAiProvider();
            var client = App(new() { ["RateLimiting:AiSearchPerStorePerHour"] = "3" }, ai).CreateClient();

            var statuses = new List<HttpStatusCode>();
            for (var i = 1; i <= 4; i++)
            {
                statuses.Add((await client.SendAsync(AsShopper(HttpMethod.Post, "/api/ai/product-search", $"192.0.2.{i}", new AiProductSearchRequest("bread")))).StatusCode);
            }

            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests], statuses);
            Assert.Equal(3, ai.StructuredCalls);
        }

        [Fact]
        public async Task Recommendations_AreCachedPerProduct()
        {
            var ai = new CountingAiProvider();
            var client = App([], ai).CreateClient();
            var products = await client.GetFromJsonAsync<List<ProductDto>>("/api/products");
            var productId = products!.First().Id;

            for (var i = 0; i < 3; i++)
            {
                var response = await client.PostAsJsonAsync("/api/ai/recommendations", new AiRecommendationRequest(productId));
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            }

            Assert.Equal(1, ai.StructuredCalls);
        }

        [Fact]
        public async Task AdminAssistant_IsLimitedPerUser()
        {
            var app = App(new() { ["RateLimiting:AdminAssistantPerHour"] = "1" });
            var client = app.CreateClient();
            var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("admin@silvano.local", "ChangeMe-Dev-123!"));
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", (await login.Content.ReadFromJsonAsync<LoginResponse>())!.AccessToken);

            var first = await client.PostAsJsonAsync("/api/ai/admin-assistant", new AiAdminAssistantRequest("How are sales?"));
            var second = await client.PostAsJsonAsync("/api/ai/admin-assistant", new AiAdminAssistantRequest("And stock?"));

            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
            Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        }
    }
}
