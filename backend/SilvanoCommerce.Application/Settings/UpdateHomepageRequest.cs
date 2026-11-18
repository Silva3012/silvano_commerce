namespace SilvanoCommerce.Application.Settings;

/// <summary>
/// The homepage layout, saved separately from the text settings so that callers sending only the text fields
/// (the admin text form, the demo store script) never reset a store's layout.
/// </summary>
public record UpdateHomepageRequest(
    List<string>? HomepageSections,
    Guid? SpotlightProductId,
    Guid? HeroProductId = null,
    /// <summary>What shoppers see drops called; blank means "Drops".</summary>
    string? DropsLabel = null
);
