namespace SilvanoCommerce.Application.Email;

/// <summary>
/// Hands an email to a background sender and returns immediately, for emails that must never slow
/// down or fail the request that triggered them (e.g. order confirmations). Delivery is best effort:
/// the queue lives in memory, so an email queued just before the API restarts can be lost.
/// </summary>
public interface IEmailOutbox
{
    /// <returns>False when the queue is full and the email was dropped.</returns>
    bool TryEnqueue(EmailMessage message);
}
