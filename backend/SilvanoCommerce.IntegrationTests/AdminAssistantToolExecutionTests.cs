using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SilvanoCommerce.Application.Ai;
using SilvanoCommerce.Application.Auth;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    [Collection("Postgres")]
    public class AdminAssistantToolExecutionTests(PostgresWebApplicationFactory factory)
    {
        /// <summary>
        /// No live Anthropic calls in the automated suite (costly, non-deterministic, and
        /// SRS section 26 itself says not to test AI by exact output) - this drives the real
        /// executeToolAsync callback itself, exactly like AnthropicAiProvider would.
        /// </summary>
        private class ScriptedToolCallingProvider : IAiProvider
        {
            public Task<string> GenerateStructuredOutputAsync(
                string systemPrompt, string userMessage, string jsonSchema, CancellationToken cancellationToken = default)
                => throw new NotImplementedException();

            public async Task<string> RunToolConversationAsync(
                string systemPrompt, string userMessage, List<AiToolDefinition> tools,
                Func<string, string, CancellationToken, Task<string>> executeToolAsync, CancellationToken cancellationToken = default)
            {
                var toolResult = await executeToolAsync("get_low_stock_products", "{}", cancellationToken);
                return $"Based on real inventory data: {toolResult}";
            }
        }

        [Fact]
        public async Task AdminAssistant_RealToolExecution_RoundTripsAgainstRealPostgres()
        {
            var aiFactory = factory.WithWebHostBuilder(builder =>
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IAiProvider>();
                    services.AddSingleton<IAiProvider, ScriptedToolCallingProvider>();
                }));
            var client = aiFactory.CreateClient();

            var loginResponse = await client.PostAsJsonAsync("/api/auth/login",
                new LoginRequest("admin@silvano.local", "ChangeMe-Dev-123!"));
            Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
            var login = await loginResponse.Content.ReadFromJsonAsync<LoginResponse>();

            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.AccessToken);

            var response = await client.PostAsJsonAsync("/api/ai/admin-assistant",
                new AiAdminAssistantRequest("Which products are low in stock?"));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var result = await response.Content.ReadFromJsonAsync<AiAdminAssistantResponseDto>();
            Assert.NotNull(result);
            Assert.Contains("get_low_stock_products", result!.ToolCalls);
            Assert.Contains("Based on real inventory data", result.Answer);
        }

        [Fact]
        public async Task AdminAssistant_WithoutToken_ReturnsUnauthorized()
        {
            var client = factory.CreateClient();

            var response = await client.PostAsJsonAsync("/api/ai/admin-assistant",
                new AiAdminAssistantRequest("anything"));

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }
}
