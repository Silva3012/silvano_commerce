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
    StoreContactDetails Contact
);
