namespace SilvanoCommerce.Application.Settings;

/// <summary>
/// The homepage sections a store can show, and in which order. The storefront renders whatever list the store
/// configured, so different kinds of store (a boutique, a DJ selling tickets) differ by configuration, not by code
/// that checks what kind of store it is (ADR-017). The frontend keeps the same keys in its section registry.
/// </summary>
public static class HomepageSections
{
    public const string Hero = "hero";
    public const string Categories = "categories";
    public const string Featured = "featured";
    public const string Videos = "videos";
    public const string Spotlight = "spotlight";
    public const string Shelves = "shelves";
    public const string Drops = "drops";

    public static readonly IReadOnlyList<string> All = [Hero, Categories, Featured, Videos, Spotlight, Shelves, Drops];

    /// <summary>What the storefront calls drops unless the owner renames them.</summary>
    public const string DefaultDropsLabel = "Drops";
    public const int MaxDropsLabelLength = 40;

    /// <summary>The original homepage: every store that hasn't chosen a layout keeps exactly this.</summary>
    public static readonly IReadOnlyList<string> Default = [Hero, Categories, Featured];
}
