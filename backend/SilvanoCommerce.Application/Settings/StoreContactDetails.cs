using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace SilvanoCommerce.Application.Settings;

/// <summary>
/// How shoppers reach the store, shown in the storefront footer. Every field is optional; empty ones are hidden.
/// Used both as the API response and as the request that replaces all of them at once.
/// </summary>
public record StoreContactDetails(
    string? Email = null,
    string? Phone = null,
    string? WhatsApp = null,
    string? Address = null,
    string? InstagramUrl = null,
    string? FacebookUrl = null,
    string? TikTokUrl = null,
    string? YouTubeUrl = null)
{
    public static readonly StoreContactDetails Empty = new();
}

/// <summary>
/// Checks and tidies contact details before they're saved. Links must point at the platform they're labelled as
/// (so a footer "Instagram" link can't send shoppers anywhere else) and are stored as plain https URLs.
/// </summary>
public static partial class StoreContactRules
{
    public const int MaxEmailLength = 320;
    public const int MaxPhoneLength = 30;
    public const int MaxAddressLength = 300;
    public const int MaxUrlLength = 300;

    private static readonly string[] InstagramHosts = ["instagram.com"];
    private static readonly string[] FacebookHosts = ["facebook.com", "fb.com"];
    private static readonly string[] TikTokHosts = ["tiktok.com"];
    private static readonly string[] YouTubeHosts = ["youtube.com", "youtu.be"];

    [GeneratedRegex(@"^[0-9+()\-\s]+$")]
    private static partial Regex PhoneCharacters();

    public static StoreContactDetails Normalise(StoreContactDetails? request)
    {
        request ??= StoreContactDetails.Empty;
        return new StoreContactDetails(
            Email: EmailAddress(request.Email),
            Phone: PhoneNumber(request.Phone, "Phone number", international: false),
            WhatsApp: PhoneNumber(request.WhatsApp, "WhatsApp number", international: true),
            Address: Address(request.Address),
            InstagramUrl: SocialUrl(request.InstagramUrl, "Instagram", InstagramHosts),
            FacebookUrl: SocialUrl(request.FacebookUrl, "Facebook", FacebookHosts),
            TikTokUrl: SocialUrl(request.TikTokUrl, "TikTok", TikTokHosts),
            YouTubeUrl: SocialUrl(request.YouTubeUrl, "YouTube", YouTubeHosts));
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? EmailAddress(string? value)
    {
        var email = Blank(value);
        if (email is null) return null;
        if (email.Length > MaxEmailLength || !new EmailAddressAttribute().IsValid(email) || email.Contains(' '))
            throw new ValidationException("Enter a valid contact email address.");
        return email;
    }

    private static string? PhoneNumber(string? value, string field, bool international)
    {
        var phone = Blank(value);
        if (phone is null) return null;
        var digits = phone.Count(char.IsAsciiDigit);
        if (phone.Length > MaxPhoneLength || !PhoneCharacters().IsMatch(phone) || digits < 6 || digits > 15)
            throw new ValidationException($"{field} should be a phone number, e.g. +27 82 123 4567.");
        // A WhatsApp link needs the country code (wa.me/27821234567), so a local number like 082... won't do.
        if (international && !phone.StartsWith('+'))
            throw new ValidationException($"{field} needs the country code, e.g. +27 82 123 4567.");
        return phone;
    }

    private static string? Address(string? value)
    {
        var address = Blank(value);
        if (address is null) return null;
        if (address.Length > MaxAddressLength)
            throw new ValidationException($"Address must be {MaxAddressLength} characters or fewer.");
        return address;
    }

    /// <summary>
    /// Accepts "instagram.com/name", "https://www.instagram.com/name/" and so on, and returns an https URL on one of
    /// the platform's own hosts with a profile path. Anything else (another site, javascript:, just the home page) is
    /// rejected.
    /// </summary>
    private static string? SocialUrl(string? value, string platform, string[] hosts)
    {
        var raw = Blank(value);
        if (raw is null) return null;

        var problem = new ValidationException($"The {platform} link should be your {platform} page, e.g. https://{hosts[0]}/yourname.");
        if (raw.Length > MaxUrlLength) throw problem;

        // No scheme typed: treat it as a web address. Anything with another scheme (javascript:, mailto:) fails below.
        var candidate = raw.Contains("://", StringComparison.Ordinal) ? raw : $"https://{raw}";
        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            || !string.IsNullOrEmpty(uri.UserInfo))
            throw problem;

        var host = uri.Host.ToLowerInvariant();
        foreach (var prefix in new[] { "www.", "m." })
        {
            if (host.StartsWith(prefix, StringComparison.Ordinal)) host = host[prefix.Length..];
        }
        if (!hosts.Contains(host) || uri.AbsolutePath.Trim('/').Length == 0)
            throw problem;

        return new UriBuilder(uri) { Scheme = Uri.UriSchemeHttps, Port = -1 }.Uri.AbsoluteUri;
    }
}
