using SilvanoCommerce.Application.Email;

namespace SilvanoCommerce.Infrastructure.Email;

/// <summary>
/// Registered when Email:Provider isn't set. The app still starts (like an unset AI key), and only
/// the features that send email fail, with a clear error.
/// </summary>
public class UnconfiguredEmailSender : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default) =>
        throw new EmailUnavailableException("Email is not configured.");
}
