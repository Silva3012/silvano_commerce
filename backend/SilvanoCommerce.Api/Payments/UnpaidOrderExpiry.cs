using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Payments;

namespace SilvanoCommerce.Api.Payments
{
    /// <summary>
    /// Every few minutes, cancels orders whose shopper went to pay and never did, so their stock goes back on sale.
    /// Each order is released in its own scope with its store set as current, which the DbContext's store guard requires.
    /// </summary>
    public class UnpaidOrderExpiry(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<UnpaidOrderExpiry> logger) : BackgroundService
    {
        private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

        /// <summary>How long an order may wait for payment. PayFast's own payment page times out well within this.</summary>
        public TimeSpan UnpaidFor => TimeSpan.FromMinutes(configuration.GetValue("Payments:UnpaidOrderMinutes", 60));

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(Interval);
            do
            {
                try
                {
                    await RunOnceAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning(ex, "Unpaid order expiry run failed");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }

        /// <summary>One pass; returns how many orders were released. Public so tests can run it directly.</summary>
        public async Task<int> RunOnceAsync(CancellationToken cancellationToken = default)
        {
            List<(Guid OrderId, Guid StoreId)> expired;
            using (var scope = scopes.CreateScope())
            {
                expired = await scope.ServiceProvider.GetRequiredService<PaymentService>().FindExpiredUnpaidAsync(UnpaidFor, cancellationToken);
            }

            var released = 0;
            foreach (var (orderId, storeId) in expired)
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    scope.ServiceProvider.GetRequiredService<ITenantContext>().SetStore(storeId);
                    if (await scope.ServiceProvider.GetRequiredService<PaymentService>().ReleaseUnpaidAsync(orderId, cancellationToken))
                    {
                        released++;
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // With several replicas, another may have just released (or the gateway just paid) the same order.
                    logger.LogWarning(ex, "Could not release unpaid order {OrderId}", orderId);
                }
            }

            if (released > 0)
            {
                logger.LogInformation("Released {Count} order(s) never paid", released);
            }
            return released;
        }
    }
}
