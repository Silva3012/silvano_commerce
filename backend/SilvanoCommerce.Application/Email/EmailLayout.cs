using System.Net;
using System.Text;

namespace SilvanoCommerce.Application.Email;

/// <summary>A call-to-action button (HTML) / plain link line (text).</summary>
public record EmailAction(string Label, string Url);

/// <summary>
/// The one layout every transactional email uses: a heading, a few short paragraphs, an optional
/// button and a footer line. Every piece of text is HTML-encoded, so store names or other values a
/// user typed can't inject markup into the HTML body.
/// </summary>
public static class EmailLayout
{
    public static EmailMessage Build(
        string to,
        string subject,
        string heading,
        IReadOnlyList<string> paragraphs,
        EmailAction? action = null,
        string? footer = null)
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

        static string E(string value) => WebUtility.HtmlEncode(value);

        var html = new StringBuilder();
        html.Append("<!doctype html><html><body style=\"margin:0;padding:24px;background:#f7f4ef;font-family:Arial,Helvetica,sans-serif;color:#1f1b16\">");
        html.Append("<div style=\"max-width:520px;margin:0 auto;background:#ffffff;border:1px solid #e7e1d8;border-radius:8px;padding:32px\">");
        html.Append($"<h1 style=\"font-size:22px;margin:0 0 16px\">{E(heading)}</h1>");
        foreach (var paragraph in paragraphs)
        {
            html.Append($"<p style=\"font-size:15px;line-height:1.5;margin:0 0 16px\">{E(paragraph)}</p>");
        }
        if (action is not null)
        {
            html.Append($"<p style=\"margin:24px 0\"><a href=\"{E(action.Url)}\" style=\"display:inline-block;background:#1f1b16;color:#ffffff;text-decoration:none;padding:12px 20px;border-radius:6px;font-weight:bold\">{E(action.Label)}</a></p>");
            html.Append($"<p style=\"font-size:13px;color:#6b635a;margin:0 0 16px\">Or paste this link into your browser: {E(action.Url)}</p>");
        }
        if (footer is not null)
        {
            html.Append($"<p style=\"font-size:13px;color:#6b635a;margin:24px 0 0\">{E(footer)}</p>");
        }
        html.Append("</div></body></html>");

        return new EmailMessage(to, subject, text.ToString().TrimEnd(), html.ToString());
    }
}
