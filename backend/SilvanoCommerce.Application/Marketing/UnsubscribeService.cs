using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;

namespace SilvanoCommerce.Application.Marketing;

/// <summary>What the unsubscribe page shows: whose emails, to which (partly hidden) address, and whether they still get them.</summary>
public record UnsubscribeInfoDto(string StoreName, string MaskedEmail, bool Subscribed);

/// <summary>
/// Unsubscribing from a store's marketing emails with the link in one of them, without signing in. The token names the
/// store and the customer; a request made for one store (the storefront page sends X-Store) never acts on another's.
/// </summary>
public class UnsubscribeService(
    IAppDbContext db,
    ITenantContext tenant,
    IUnsubscribeTokens tokens,
    MarketingMessageFactory messages,
    TimeProvider clock)
{
    /// <returns>Null when the token isn't valid here or the customer no longer exists.</returns>
    public async Task<UnsubscribeInfoDto?> DescribeAsync(string? token, CancellationToken cancellationToken = default)
    {
        var customerId = Resolve(token);
        if (customerId is null) return null;
        var customer = await db.Customers.AsNoTracking()
            .Where(c => c.Id == customerId)
            .Select(c => new { c.Email, c.MarketingConsentAt })
            .SingleOrDefaultAsync(cancellationToken);
        if (customer is null) return null;

        var sender = await messages.LoadSenderAsync(cancellationToken);
        return new UnsubscribeInfoDto(sender.StoreName, Mask(customer.Email), customer.MarketingConsentAt is not null);
    }

    /// <summary>Withdraws the customer's marketing consent. Doing it twice is fine.</summary>
    /// <returns>False when the token isn't valid here or the customer no longer exists.</returns>
    public async Task<bool> UnsubscribeAsync(string? token, CancellationToken cancellationToken = default)
    {
        var customerId = Resolve(token);
        if (customerId is null) return false;
        var customer = await db.Customers.SingleOrDefaultAsync(c => c.Id == customerId, cancellationToken);
        if (customer is null) return false;

        customer.WithdrawMarketingConsent(clock.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>
    /// The token's customer, with the token's store set as the current one. A request already acting for a store (the
    /// storefront page) only accepts tokens for that store; one-click requests from mail apps carry no store, so the
    /// token decides.
    /// </summary>
    private Guid? Resolve(string? token)
    {
        if (string.IsNullOrWhiteSpace(token) || !tokens.TryRead(token, out var storeId, out var customerId)) return null;
        if (tenant.StoreId is { } current && current != storeId) return null;
        tenant.SetStore(storeId);
        return customerId;
    }

    /// <summary>"thandi@example.com" → "t*****@example.com": enough to recognise, not enough to harvest.</summary>
    public static string Mask(string email)
    {
        var at = email.IndexOf('@');
        if (at <= 0) return "***";
        return $"{email[0]}{new string('*', Math.Max(3, at - 1))}{email[at..]}";
    }
}
