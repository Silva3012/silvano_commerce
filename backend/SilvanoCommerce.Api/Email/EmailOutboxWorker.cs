using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Infrastructure.Email;

namespace SilvanoCommerce.Api.Email
{
    /// <summary>
    /// Sends the emails queued in <see cref="ChannelEmailOutbox"/>, one at a time, in the background. A
    /// failed or slow send is logged and skipped; it never affects the request that queued the email.
    /// </summary>
    public class EmailOutboxWorker(ChannelEmailOutbox outbox, IEmailSender sender, ILogger<EmailOutboxWorker> logger)
        : BackgroundService
    {
        private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(30);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await foreach (var message in outbox.Reader.ReadAllAsync(stoppingToken))
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                timeout.CancelAfter(SendTimeout);
                try
                {
                    await sender.SendAsync(message, timeout.Token);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    // Covers provider errors, an unconfigured provider, and the send timing out.
                    logger.LogWarning(ex, "Queued email '{Subject}' could not be sent", message.Subject);
                }
            }
        }
    }
}
