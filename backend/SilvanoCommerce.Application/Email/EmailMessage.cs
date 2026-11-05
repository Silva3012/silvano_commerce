namespace SilvanoCommerce.Application.Email;

/// <summary>An email with both a plain-text and an HTML body (clients pick whichever they render).</summary>
public record EmailMessage(string To, string Subject, string TextBody, string HtmlBody);
