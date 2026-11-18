using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Settings;

namespace SilvanoCommerce.Application.Marketing;

/// <summary>Who a marketing email is from: the store's name as shoppers see it, its address and its contact email.</summary>
public record MarketingSender(Guid StoreId, string Slug, string StoreName, string? ContactEmail);

/// <summary>What an owner wrote, plus the drop it's about (if any).</summary>
public record MarketingContent(string Subject, string Body, Guid? DropId, string? DropName);

/// <summary>
/// Builds the email each person gets: the owner's text in the shared email layout, a button to the drop for drop
/// emails, and a footer saying who it's from, why they're getting it and how to stop (POPIA s69: direct marketing must
/// identify the sender and offer an opt-out in every message). Each copy has the reader's own unsubscribe link, also
/// as a List-Unsubscribe header so mail apps can offer one-click unsubscribe.
/// </summary>
public class MarketingMessageFactory(
    IAppDbContext db,
    ITenantContext tenant,
    StoreSettingsService storeSettings,
    IMarketingLinks links,
    IUnsubscribeTokens tokens)
{
    /// <summary>The current store, as the sender of its marketing emails.</summary>
    public async Task<MarketingSender> LoadSenderAsync(CancellationToken cancellationToken = default)
    {
        var storeId = tenant.StoreId ?? throw new InvalidOperationException("No store is set.");
        var store = await db.Stores.Where(s => s.Id == storeId).Select(s => new { s.Slug, s.Name }).SingleAsync(cancellationToken);
        var settings = await storeSettings.GetAsync(cancellationToken);
        // A store that never set its name has the platform's default one; an email must name the store itself.
        var name = settings.StoreName != StoreSettingsService.Defaults.StoreName ? settings.StoreName : store.Name;
        return new MarketingSender(storeId, store.Slug, name, settings.Contact.Email);
    }

    /// <summary>The copy one customer gets, with their own unsubscribe link.</summary>
    public EmailMessage ForCustomer(MarketingSender sender, MarketingContent content, Guid customerId, string to)
    {
        var token = tokens.Create(sender.StoreId, customerId);
        return Build(sender, content, to, links.Unsubscribe(sender.Slug, token), links.UnsubscribeOneClick(token));
    }

    /// <summary>
    /// A test copy for the owner. Its unsubscribe link goes to the unsubscribe page with a "test" token, which explains
    /// that the real emails carry a working link; no one is unsubscribed by it.
    /// </summary>
    public EmailMessage ForTest(MarketingSender sender, MarketingContent content, string to)
    {
        var message = Build(sender, content, to, links.Unsubscribe(sender.Slug, "test"), links.UnsubscribeOneClick("test"));
        return message with { Subject = $"[Test] {message.Subject}" };
    }

    private EmailMessage Build(MarketingSender sender, MarketingContent content, string to, string unsubscribeUrl, string oneClickUrl)
    {
        var action = content.DropId is { } dropId && content.DropName is { } dropName
            ? new EmailAction($"See {dropName}", links.Drop(sender.Slug, dropId))
            : null;

        var footer = new List<string>
        {
            $"From {sender.StoreName}, sent with Silvano Commerce. You're getting this because you agreed to news and offers from {sender.StoreName}.",
        };
        if (sender.ContactEmail is not null)
        {
            footer.Add($"Questions? Reply to this email or write to {sender.ContactEmail}.");
        }
        var message = EmailLayout.Build(
            to,
            content.Subject,
            heading: content.Subject,
            Paragraphs(content.Body),
            action,
            string.Join("\n", footer),
            linkify: true,
            // The token makes the address long; as the word "Unsubscribe" it can't stretch the email on a phone.
            footerLink: new EmailAction("Unsubscribe", unsubscribeUrl));

        return message with
        {
            ReplyTo = sender.ContactEmail,
            Headers = new Dictionary<string, string>
            {
                ["List-Unsubscribe"] = $"<{oneClickUrl}>",
                ["List-Unsubscribe-Post"] = "List-Unsubscribe=One-Click",
            },
        };
    }

    /// <summary>Paragraphs are separated by blank lines; single line breaks stay inside a paragraph.</summary>
    public static List<string> Paragraphs(string body) =>
        System.Text.RegularExpressions.Regex.Split(body.Replace("\r\n", "\n"), @"\n[ \t]*\n")
            .Select(p => p.Trim('\n', ' ', '\t'))
            .Where(p => p.Length > 0)
            .ToList();
}
