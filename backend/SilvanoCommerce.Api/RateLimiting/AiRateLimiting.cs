using System.Threading.RateLimiting;
using SilvanoCommerce.Api.Auth;

namespace SilvanoCommerce.Api.RateLimiting
{
    public enum AiEndpoint
    {
        ProductSearch,
        Recommendations,
        AdminAssistant,
        ProductDraft,
    }

    /// <summary>Marks an endpoint that calls the AI provider, so <see cref="AiRateLimiting"/> limits it.</summary>
    [AttributeUsage(AttributeTargets.Method)]
    public class AiRateLimitAttribute(AiEndpoint endpoint) : Attribute
    {
        public AiEndpoint Endpoint { get; } = endpoint;
    }

    /// <summary>
    /// Limits on the endpoints that cost money per call. Two checks, both must pass:
    /// <list type="bullet">
    /// <item>Per caller: each shopper's IP for the public endpoints, each signed-in user for the admin assistant.</item>
    /// <item>Per store, for AI search: a ceiling on the store's total, so spend stays bounded even when many
    /// different IPs search one store. Recommendations don't need one: they're cached per product, so a store
    /// can trigger at most one AI call per product per hour.</item>
    /// </list>
    /// Limits are read from configuration (<c>RateLimiting:*</c>) at startup.
    /// </summary>
    public static class AiRateLimiting
    {
        public static PartitionedRateLimiter<HttpContext> Create(IConfiguration configuration)
        {
            var searchPerMinute = configuration.GetValue("RateLimiting:AiSearchPerMinute", 10);
            var searchPerStorePerHour = configuration.GetValue("RateLimiting:AiSearchPerStorePerHour", 200);
            var recommendationsPerMinute = configuration.GetValue("RateLimiting:RecommendationsPerMinute", 30);
            var assistantPerHour = configuration.GetValue("RateLimiting:AdminAssistantPerHour", 30);
            // Drafts read a photo, so they cost more per call than the other admin feature.
            var draftsPerHour = configuration.GetValue("RateLimiting:ProductDraftsPerHour", 20);

            var perCaller = PartitionedRateLimiter.Create<HttpContext, string>(context => EndpointOf(context) switch
            {
                AiEndpoint.ProductSearch => Window($"search:{ClientIp(context)}", searchPerMinute, TimeSpan.FromMinutes(1)),
                AiEndpoint.Recommendations => Window($"recommendations:{ClientIp(context)}", recommendationsPerMinute, TimeSpan.FromMinutes(1)),
                AiEndpoint.AdminAssistant => Window($"assistant:{context.User.UserId()}", assistantPerHour, TimeSpan.FromHours(1)),
                AiEndpoint.ProductDraft => Window($"draft:{context.User.UserId()}", draftsPerHour, TimeSpan.FromHours(1)),
                _ => RateLimitPartition.GetNoLimiter("unlimited"),
            });

            var perStore = PartitionedRateLimiter.Create<HttpContext, string>(context => EndpointOf(context) switch
            {
                AiEndpoint.ProductSearch => Window(
                    $"search-store:{context.Request.Headers["X-Store"].ToString().ToLowerInvariant()}",
                    searchPerStorePerHour, TimeSpan.FromHours(1)),
                _ => RateLimitPartition.GetNoLimiter("unlimited"),
            });

            return PartitionedRateLimiter.CreateChained(perCaller, perStore);
        }

        private static AiEndpoint? EndpointOf(HttpContext context) =>
            context.GetEndpoint()?.Metadata.GetMetadata<AiRateLimitAttribute>()?.Endpoint;

        private static string ClientIp(HttpContext context) =>
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        private static RateLimitPartition<string> Window(string key, int permits, TimeSpan window) =>
            RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permits,
                Window = window,
            });
    }
}
