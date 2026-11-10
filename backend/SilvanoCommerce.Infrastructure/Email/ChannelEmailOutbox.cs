using System.Threading.Channels;
using SilvanoCommerce.Application.Email;

namespace SilvanoCommerce.Infrastructure.Email;

/// <summary>
/// An in-memory queue of emails waiting to be sent by <c>EmailOutboxWorker</c>. Bounded, so a burst of
/// orders while the email provider is down can't grow memory without limit: when it's full, new emails are
/// dropped (and the caller logs it) rather than blocking the request that queued them.
/// </summary>
public class ChannelEmailOutbox : IEmailOutbox
{
    public const int Capacity = 1000;

    private readonly Channel<EmailMessage> _channel = Channel.CreateBounded<EmailMessage>(
        new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    public ChannelReader<EmailMessage> Reader => _channel.Reader;

    // With DropWrite, TryWrite succeeds even when it discards the item, so check the room first.
    public bool TryEnqueue(EmailMessage message) =>
        _channel.Reader.Count < Capacity && _channel.Writer.TryWrite(message);
}
