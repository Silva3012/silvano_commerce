using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Stores;

namespace SilvanoCommerce.Api.Stores
{
    /// <summary>
    /// Once an hour, deletes signups whose verification link expired unused, so their store addresses
    /// can be taken again. Each store is deleted in its own scope with that store set as the current one,
    /// which is what the DbContext's store guard requires.
    /// </summary>
    public class AbandonedSignupCleanup(IServiceScopeFactory scopes, ILogger<AbandonedSignupCleanup> logger) : BackgroundService
    {
        private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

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
                    // One bad run (e.g. the database briefly unavailable) shouldn't stop future runs.
                    logger.LogWarning(ex, "Abandoned signup cleanup run failed");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }

        /// <summary>One cleanup pass; returns how many stores were deleted. Public so tests can run it directly.</summary>
        public async Task<int> RunOnceAsync(CancellationToken cancellationToken = default)
        {
            List<Guid> abandoned;
            using (var scope = scopes.CreateScope())
            {
                abandoned = await scope.ServiceProvider.GetRequiredService<AbandonedSignupService>().FindAbandonedAsync(cancellationToken);
            }

            var deleted = 0;
            foreach (var storeId in abandoned)
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    scope.ServiceProvider.GetRequiredService<ITenantContext>().SetStore(storeId);
                    if (await scope.ServiceProvider.GetRequiredService<AbandonedSignupService>().DeleteAsync(storeId, cancellationToken))
                    {
                        deleted++;
                    }
                    else
                    {
                        logger.LogWarning("Pending store {StoreId} looked abandoned but wasn't deleted", storeId);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // With several API replicas, another one may have just deleted the same store.
                    logger.LogWarning(ex, "Could not delete abandoned store {StoreId}", storeId);
                }
            }

            if (deleted > 0)
            {
                logger.LogInformation("Deleted {Count} abandoned store signup(s)", deleted);
            }
            return deleted;
        }
    }
}
