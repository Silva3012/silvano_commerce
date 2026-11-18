using Azure;
using Azure.Communication.Email;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SilvanoCommerce.Application.Email;
using AcsEmailMessage = Azure.Communication.Email.EmailMessage;
using EmailMessage = SilvanoCommerce.Application.Email.EmailMessage;

namespace SilvanoCommerce.Infrastructure.Email;

/// <summary>Azure Communication Services Email, used in staging and production.</summary>
public class AzureCommunicationEmailSender : IEmailSender
{
    private readonly EmailClient _client;
    private readonly EmailOptions _options;
    private readonly ILogger<AzureCommunicationEmailSender> _logger;

    public AzureCommunicationEmailSender(IOptions<EmailOptions> options, ILogger<AzureCommunicationEmailSender> logger)
    {
        _options = options.Value;
        _client = new EmailClient(_options.AzureCommunicationServices.ConnectionString);
        _logger = logger;
    }

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        var email = new AcsEmailMessage(
            senderAddress: _options.FromAddress,
            recipientAddress: message.To,
            content: new EmailContent(message.Subject) { PlainText = message.TextBody, Html = message.HtmlBody });
        if (message.ReplyTo is not null)
        {
            email.ReplyTo.Add(new EmailAddress(message.ReplyTo));
        }
        foreach (var (name, value) in message.Headers ?? new Dictionary<string, string>())
        {
            email.Headers.Add(name, value);
        }

        try
        {
            // Started = accepted for delivery. Waiting for Completed polls for several seconds per
            // email; delivery failures after acceptance show up in the resource's logs instead.
            await _client.SendAsync(WaitUntil.Started, email, cancellationToken);
        }
        catch (RequestFailedException ex)
        {
            _logger.LogWarning(ex, "Azure Communication Services send of '{Subject}' failed", message.Subject);
            throw new EmailUnavailableException("Email could not be sent.", ex);
        }
    }
}
