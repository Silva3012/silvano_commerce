using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace SilvanoCommerce.Application.Email;

/// <summary>A call-to-action button (HTML) / plain link line (text).</summary>
public record EmailAction(string Label, string Url);

/// <summary>
/// The one layout every transactional email uses: a heading, a few short paragraphs, an optional
/// button and a footer line. Every piece of text is HTML-encoded, so store names or other values a
/// user typed can't inject markup into the HTML body.
/// </summary>
public static partial class EmailLayout
{
    /// <param name="linkify">
    /// For text a person wrote (marketing emails): web addresses in the paragraphs and footer become clickable, and line
    /// breaks inside a paragraph or the footer are kept. Applied after encoding, so it never lets markup through.
    /// </param>
    /// <param name="footerLink">
    /// A link after the footer (an unsubscribe link): its label is the link in the HTML body, so a long address never
    /// stretches the layout; the plain-text body shows "Label: address".
    /// </param>
    public static EmailMessage Build(
        string to,
        string subject,
        string heading,
        IReadOnlyList<string> paragraphs,
        EmailAction? action = null,
        string? footer = null,
        bool linkify = false,
        EmailAction? footerLink = null)
    {
        var text = new StringBuilder();
        text.AppendLine(heading).AppendLine();
        foreach (var paragraph in paragraphs)
        {
            text.AppendLine(paragraph).AppendLine();
        }
        if (action is not null)
        {
            text.AppendLine($"{action.Label}: {action.Url}").AppendLine();
        }
        if (footer is not null)
        {
            text.AppendLine(footer);
        }
        if (footerLink is not null)
        {
            text.AppendLine($"{footerLink.Label}: {footerLink.Url}");
        }

        static string E(string value) => WebUtility.HtmlEncode(value);
        string Prose(string value) => linkify ? Linkify(value) : E(value);

        var html = new StringBuilder();
        html.Append("<!doctype html><html><body style=\"margin:0;padding:24px;background:#f7f4ef;font-family:Arial,Helvetica,sans-serif;color:#1f1b16\">");
        html.Append("<div style=\"max-width:520px;margin:0 auto;background:#ffffff;border:1px solid #e7e1d8;border-radius:8px;padding:32px\">");
        html.Append($"<h1 style=\"font-size:22px;margin:0 0 16px\">{E(heading)}</h1>");
        foreach (var paragraph in paragraphs)
        {
            html.Append($"<p style=\"font-size:15px;line-height:1.5;margin:0 0 16px\">{Prose(paragraph)}</p>");
        }
        if (action is not null)
        {
            html.Append($"<p style=\"margin:24px 0\"><a href=\"{E(action.Url)}\" style=\"display:inline-block;background:#1f1b16;color:#ffffff;text-decoration:none;padding:12px 20px;border-radius:6px;font-weight:bold\">{E(action.Label)}</a></p>");
            html.Append($"<p style=\"font-size:13px;color:#6b635a;margin:0 0 16px\">Or paste this link into your browser: {E(action.Url)}</p>");
        }
        if (footer is not null)
        {
            html.Append($"<p style=\"font-size:13px;color:#6b635a;margin:24px 0 0\">{Prose(footer)}</p>");
        }
        if (footerLink is not null)
        {
            html.Append($"<p style=\"font-size:13px;color:#6b635a;margin:8px 0 0\"><a href=\"{E(footerLink.Url)}\" style=\"color:#6b635a\">{E(footerLink.Label)}</a></p>");
        }
        html.Append("</div></body></html>");

        return new EmailMessage(to, subject, text.ToString().TrimEnd(), html.ToString());
    }

    // An encoded http(s) address: no spaces, no '<', and '&' only as the encoded "&amp;" of a query string (so an encoded
    // quote, "&quot;", ends it).
    [GeneratedRegex(@"https?://[^\s<&]+(?:&amp;[^\s<&]+)*", RegexOptions.IgnoreCase)]
    private static partial Regex EncodedUrl();

    /// <summary>
    /// HTML-encodes the text, then turns web addresses into links and line breaks into &lt;br&gt;. Everything is encoded
    /// first, so a link's text and address are exactly what was typed, with no way to add attributes or markup.
    /// </summary>
    public static string Linkify(string text)
    {
        var encoded = WebUtility.HtmlEncode(text.Replace("\r\n", "\n"));
        var linked = EncodedUrl().Replace(encoded, match =>
        {
            // Punctuation right after an address ("see https://x.co/a.") belongs to the sentence, not the link.
            var url = match.Value.TrimEnd('.', ',', ';', ':', '!', '?', ')');
            var rest = match.Value[url.Length..];
            return $"<a href=\"{url}\" style=\"color:#1f1b16;word-break:break-all\">{url}</a>{rest}";
        });
        return linked.Replace("\n", "<br>");
    }
}
