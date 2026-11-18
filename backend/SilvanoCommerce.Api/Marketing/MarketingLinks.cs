using Microsoft.Extensions.Options;
using SilvanoCommerce.Api.Accounts;
using SilvanoCommerce.Api.Payments;
using SilvanoCommerce.Application.Marketing;

namespace SilvanoCommerce.Api.Marketing
{
    /// <summary>Readers land on frontend pages; mail apps' one-click unsubscribe posts straight to this API.</summary>
    public class MarketingLinks(IOptions<FrontendOptions> frontend, IOptions<PublicApiOptions> api) : IMarketingLinks
    {
        private string Frontend => frontend.Value.BaseUrl.TrimEnd('/');

        public string Unsubscribe(string storeSlug, string token) =>
            $"{Frontend}/s/{Uri.EscapeDataString(storeSlug)}/unsubscribe?token={Uri.EscapeDataString(token)}";

        public string UnsubscribeOneClick(string token) =>
            $"{api.Value.PublicBaseUrl.TrimEnd('/')}/api/unsubscribe/one-click?token={Uri.EscapeDataString(token)}";

        public string Drop(string storeSlug, Guid dropId) =>
            $"{Frontend}/s/{Uri.EscapeDataString(storeSlug)}/drops/{dropId}";
    }

    /// <summary>How fast the worker sends marketing email ("Marketing" section, next to the daily limit).</summary>
    public class MarketingWorkerOptions
    {
        public const string SectionName = "Marketing";

        /// <summary>Seconds between sending rounds.</summary>
        public int TickSeconds { get; set; } = 30;

        /// <summary>
        /// Copies per store per round. With the defaults that's 10 a minute per store, which keeps within the sending
        /// limits of Azure's managed email domain (ADR-018); raise it once the platform sends from its own domain.
        /// </summary>
        public int SendsPerTick { get; set; } = 5;
    }

    /// <summary>
    /// Sends queued marketing emails in rounds: each round finds the stores with copies due and sends a few for each, in
    /// a scope with that store set as the current one (what the DbContext's store guard requires).
    /// </summary>
    public class MarketingEmailWorker(
        IServiceScopeFactory scopes,
        IOptions<MarketingWorkerOptions> options,
        ILogger<MarketingEmailWorker> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, options.Value.TickSeconds)));
            do
            {
                try
                {
                    await RunOnceAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // One bad round (e.g. the database briefly unavailable) shouldn't stop the next.
                    logger.LogWarning(ex, "Marketing email round failed");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }

        /// <summary>One sending round; returns how many copies were sent. Public so tests can run it directly.</summary>
        public async Task<int> RunOnceAsync(CancellationToken cancellationToken = default)
        {
            List<Guid> stores;
            using (var scope = scopes.CreateScope())
            {
                stores = await scope.ServiceProvider.GetRequiredService<MarketingDispatchService>().FindDueStoresAsync(cancellationToken);
            }

            var sent = 0;
            foreach (var storeId in stores)
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    sent += await scope.ServiceProvider.GetRequiredService<MarketingDispatchService>()
                        .SendDueAsync(storeId, Math.Max(1, options.Value.SendsPerTick), cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // One store's problem shouldn't hold up the others' emails.
                    logger.LogWarning(ex, "Could not send marketing email for store {StoreId}", storeId);
                }
            }

            if (sent > 0)
            {
                logger.LogInformation("Sent {Count} marketing email(s)", sent);
            }
            return sent;
        }
    }
}
