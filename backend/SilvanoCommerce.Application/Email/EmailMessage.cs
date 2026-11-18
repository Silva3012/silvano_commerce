namespace SilvanoCommerce.Application.Email;

/// <summary>
/// An email with both a plain-text and an HTML body (clients pick whichever they render). <paramref name="ReplyTo"/>
/// sends replies somewhere other than the platform's no-reply sender (a store's own address), and
/// <paramref name="Headers"/> carries extra headers such as List-Unsubscribe on marketing emails.
/// </summary>
public record EmailMessage(
    string To,
    string Subject,
    string TextBody,
    string HtmlBody,
    string? ReplyTo = null,
    IReadOnlyDictionary<string, string>? Headers = null);
