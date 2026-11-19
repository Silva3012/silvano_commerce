namespace SilvanoCommerce.Application.Settings;

public record StoreSettingsDto(
    string StoreName,
    string HeroEyebrow,
    string HeroHeadline,
    string HeroSubtext,
    string SearchPlaceholder,
    string BusinessDescription,
    IReadOnlyList<string> HomepageSections,
    Guid? SpotlightProductId,
    Guid? HeroProductId,
    StoreContactDetails Contact,
    /// <summary>What the storefront calls drops; always filled ("Drops" unless the owner renamed them).</summary>
    string DropsLabel,
    /// <summary>Collection and delivery: which the store offers and what checkout says about them.</summary>
    StoreFulfilmentSettings Fulfilment
);
