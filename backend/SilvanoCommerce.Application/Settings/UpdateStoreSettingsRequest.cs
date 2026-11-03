namespace SilvanoCommerce.Application.Settings;

public record UpdateStoreSettingsRequest(
    string StoreName,
    string HeroEyebrow,
    string HeroHeadline,
    string HeroSubtext,
    string SearchPlaceholder,
    string BusinessDescription
);
