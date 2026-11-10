using System.Net;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    /// <summary>The endpoints Azure Container Apps probes (see infra/environment.bicep).</summary>
    [Collection("Postgres")]
    public class HealthCheckTests(PostgresWebApplicationFactory factory)
    {
        private static HttpClient WithoutStore(HttpClient client)
        {
            client.DefaultRequestHeaders.Remove("X-Store");
            return client;
        }

        [Theory]
        [InlineData("/health/live")]
        [InlineData("/health/ready")]
        public async Task HealthEndpoints_AnswerHealthy_WithoutAStoreHeader(string path)
        {
            var response = await WithoutStore(factory.CreateClient()).GetAsync(path);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task AFailingReadinessCheck_FailsReady_ButNotLive()
        {
            // Stands in for the database being unreachable: the replica should leave rotation (ready fails)
            // without being restarted (live still passes).
            var app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddHealthChecks().AddCheck("broken", () => HealthCheckResult.Unhealthy("down"), tags: ["ready"])));
            var client = WithoutStore(app.CreateClient());

            var ready = await client.GetAsync("/health/ready");
            var live = await client.GetAsync("/health/live");

            Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
            Assert.Equal("Unhealthy", await ready.Content.ReadAsStringAsync());
            Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        }
    }
}
