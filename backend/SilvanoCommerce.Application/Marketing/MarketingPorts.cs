namespace SilvanoCommerce.Application.Marketing;

/// <summary>
/// Unsubscribe tokens: a tamper-proof, non-expiring reference to one customer of one store, put in every marketing
/// email so the link works without signing in. Implemented in Infrastructure with Data Protection.
/// </summary>
public interface IUnsubscribeTokens
{
    string Create(Guid storeId, Guid customerId);

    /// <returns>False for anything that isn't a token this platform issued.</returns>
    bool TryRead(string token, out Guid storeId, out Guid customerId);
}

/// <summary>The absolute URLs a marketing email links to. Implemented in Api from configuration, like IAccountLinks.</summary>
public interface IMarketingLinks
{
    /// <summary>The storefront page that asks the reader to confirm unsubscribing.</summary>
    string Unsubscribe(string storeSlug, string token);

    /// <summary>The API address mail apps post to for one-click unsubscribe (RFC 8058), without opening a page.</summary>
    string UnsubscribeOneClick(string token);

    /// <summary>The drop's page on the storefront.</summary>
    string Drop(string storeSlug, Guid dropId);
}

/// <summary>Limits on marketing email, set from configuration ("Marketing").</summary>
public class MarketingLimits
{
    public const string SectionName = "Marketing";

    /// <summary>
    /// How many people one store can email in any 24 hours. Every store sends from the platform's address, so this
    /// protects its sending reputation (and Azure's sending quota) from one store's mistake.
    /// </summary>
    public int MaxRecipientsPerStorePerDay { get; set; } = 200;
}
