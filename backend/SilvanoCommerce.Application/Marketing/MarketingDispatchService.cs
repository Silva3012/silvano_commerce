using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Marketing;

/// <summary>
/// Sends queued marketing emails a few at a time (the background worker calls it), one store at a time with that store
/// set as the current one. Each recipient is claimed before sending, so two API replicas never send the same copy;
/// consent is checked again just before sending; failures are retried with growing gaps, then given up on.
/// </summary>
public class MarketingDispatchService(
    IAppDbContext db,
    ITenantContext tenant,
    MarketingMessageFactory messages,
    IEmailSender sender,
    TimeProvider clock,
    ILogger<MarketingDispatchService> logger)
{
    /// <summary>A claim older than this belongs to a worker that stopped mid-send (e.g. a replica was replaced).</summary>
    public static readonly TimeSpan StuckAfter = TimeSpan.FromMinutes(10);

    /// <summary>Waits after the 1st, 2nd, 3rd and 4th failed attempt; the 5th failure gives up.</summary>
    public static readonly TimeSpan[] RetryDelays =
        [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(60)];

    public static int MaxAttempts => RetryDelays.Length + 1;

    /// <summary>The stores with copies due now (or stuck mid-send). The one cross-store query; it reads only store ids.</summary>
    public async Task<List<Guid>> FindDueStoresAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var stuck = now - StuckAfter;
        return await db.MarketingEmailRecipients.IgnoreQueryFilters()
            .Where(r => (r.Status == MarketingRecipientStatus.Pending && r.NextAttemptAt <= now)
                || (r.Status == MarketingRecipientStatus.Sending && r.ClaimedAt < stuck))
            .Select(r => r.StoreId)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Sends up to <paramref name="max"/> of the store's due copies, oldest first. Stops at the first send that fails:
    /// that is usually the provider's rate limit, which the rest would hit too. Returns how many were sent.
    /// </summary>
    public async Task<int> SendDueAsync(Guid storeId, int max, CancellationToken cancellationToken = default)
    {
        tenant.SetStore(storeId);
        var now = clock.GetUtcNow().UtcDateTime;
        await ReleaseStuckAsync(now, cancellationToken);

        var due = await db.MarketingEmailRecipients
            .Where(r => r.Status == MarketingRecipientStatus.Pending && r.NextAttemptAt <= now)
            .OrderBy(r => r.NextAttemptAt)
            .Take(max)
            .Select(r => r.Id)
            .ToListAsync(cancellationToken);
        if (due.Count == 0) return 0;

        var from = await messages.LoadSenderAsync(cancellationToken);
        var sent = 0;
        foreach (var id in due)
        {
            var recipient = await db.MarketingEmailRecipients.Include(r => r.MarketingEmail).SingleAsync(r => r.Id == id, cancellationToken);
            if (recipient.Status != MarketingRecipientStatus.Pending) continue;
            if (!await TryClaimAsync(recipient, cancellationToken)) continue;

            // They may have unsubscribed since the email was sent off; consent is checked again right before their copy.
            var customer = await db.Customers.AsNoTracking()
                .Where(c => c.Id == recipient.CustomerId)
                .Select(c => new { c.Email, c.MarketingConsentAt })
                .SingleOrDefaultAsync(cancellationToken);
            if (customer?.MarketingConsentAt is null)
            {
                recipient.Status = MarketingRecipientStatus.Skipped;
                await db.SaveChangesAsync(cancellationToken);
                continue;
            }

            var email = recipient.MarketingEmail;
            var content = new MarketingContent(email.Subject, email.Body, email.DropId, email.DropName);
            try
            {
                await sender.SendAsync(messages.ForCustomer(from, content, recipient.CustomerId, recipient.Email), cancellationToken);
            }
            catch (EmailUnavailableException ex)
            {
                recipient.Attempts++;
                recipient.LastError = Truncate(ex.InnerException?.Message ?? ex.Message, 300);
                if (recipient.Attempts >= MaxAttempts)
                {
                    recipient.Status = MarketingRecipientStatus.Failed;
                    logger.LogWarning("Gave up on marketing email {EmailId} to recipient {RecipientId} after {Attempts} attempts",
                        email.Id, recipient.Id, recipient.Attempts);
                }
                else
                {
                    recipient.Status = MarketingRecipientStatus.Pending;
                    recipient.NextAttemptAt = clock.GetUtcNow().UtcDateTime + RetryDelays[recipient.Attempts - 1];
                }
                await db.SaveChangesAsync(cancellationToken);
                break;
            }

            recipient.Status = MarketingRecipientStatus.Sent;
            recipient.SentAt = clock.GetUtcNow().UtcDateTime;
            recipient.LastError = null;
            await db.SaveChangesAsync(cancellationToken);
            sent++;
        }
        return sent;
    }

    /// <summary>Pending to Sending. False when another worker claimed it first (the status was a concurrency token).</summary>
    private async Task<bool> TryClaimAsync(MarketingEmailRecipient recipient, CancellationToken cancellationToken)
    {
        recipient.Status = MarketingRecipientStatus.Sending;
        recipient.ClaimedAt = clock.GetUtcNow().UtcDateTime;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException ex)
        {
            foreach (var entry in ex.Entries) entry.State = EntityState.Detached;
            return false;
        }
    }

    /// <summary>
    /// Copies claimed long ago by a worker that never finished go back in the queue. If that worker had in fact sent
    /// before stopping, the person gets it twice: rare, and better than never sending (ADR-018).
    /// </summary>
    private async Task ReleaseStuckAsync(DateTime now, CancellationToken cancellationToken)
    {
        var stuck = await db.MarketingEmailRecipients
            .Where(r => r.Status == MarketingRecipientStatus.Sending && r.ClaimedAt < now - StuckAfter)
            .ToListAsync(cancellationToken);
        if (stuck.Count == 0) return;

        foreach (var recipient in stuck)
        {
            recipient.Status = MarketingRecipientStatus.Pending;
            recipient.ClaimedAt = null;
            recipient.NextAttemptAt = now;
        }
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            logger.LogWarning("Released {Count} marketing email copies stuck mid-send", stuck.Count);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            // Another replica released (or claimed) them first.
            foreach (var entry in ex.Entries) entry.State = EntityState.Detached;
        }
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
