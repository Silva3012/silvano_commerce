namespace SilvanoCommerce.Application.Email;

/// <summary>
/// Sends transactional email. Implementations live in Infrastructure: SMTP (Mailpit locally) and
/// Azure Communication Services (staging/production). Throws <see cref="EmailUnavailableException"/>
/// when the message can't be handed to the provider.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
