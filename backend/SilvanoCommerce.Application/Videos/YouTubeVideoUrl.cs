using System.Text.RegularExpressions;

namespace SilvanoCommerce.Application.Videos;

/// <summary>
/// Reads the video id out of a YouTube link. Only the id is kept: the storefront builds the embed address itself,
/// so nothing a store owner types (a different host, a script URL, pasted iframe HTML) is ever rendered.
/// </summary>
public static partial class YouTubeVideoUrl
{
    public const int MaxInputLength = 2048;

    private static readonly HashSet<string> YouTubeHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "youtube.com", "www.youtube.com", "m.youtube.com", "music.youtube.com",
        "youtube-nocookie.com", "www.youtube-nocookie.com",
    };

    private static readonly HashSet<string> IdPathPrefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        "shorts", "embed", "live", "v",
    };

    [GeneratedRegex("^[A-Za-z0-9_-]{11}$")]
    private static partial Regex VideoIdPattern();

    public static bool IsValidVideoId(string? id) => id is not null && VideoIdPattern().IsMatch(id);

    /// <summary>The canonical watch address for a stored id.</summary>
    public static string WatchUrl(string videoId) => $"https://www.youtube.com/watch?v={videoId}";

    public static bool TryParse(string? input, out string videoId)
    {
        videoId = string.Empty;
        if (string.IsNullOrWhiteSpace(input) || input.Length > MaxInputLength)
            return false;

        var text = input.Trim();
        // Accept a link pasted without its scheme ("youtu.be/abc..."), but never any scheme other than http(s).
        if (!text.Contains("://", StringComparison.Ordinal))
            text = "https://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            return false;

        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        string? candidate = null;

        if (uri.Host.Equals("youtu.be", StringComparison.OrdinalIgnoreCase))
        {
            candidate = segments.Length == 1 ? segments[0] : null;
        }
        else if (YouTubeHosts.Contains(uri.Host))
        {
            if (segments.Length == 1 && segments[0].Equals("watch", StringComparison.OrdinalIgnoreCase))
                candidate = QueryValue(uri.Query, "v");
            else if (segments.Length == 2 && IdPathPrefixes.Contains(segments[0]))
                candidate = segments[1];
        }

        if (!IsValidVideoId(candidate))
            return false;

        videoId = candidate!;
        return true;
    }

    private static string? QueryValue(string query, string name)
    {
        foreach (var pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            if (parts.Length == 2 && parts[0] == name)
                return Uri.UnescapeDataString(parts[1]);
        }
        return null;
    }
}
