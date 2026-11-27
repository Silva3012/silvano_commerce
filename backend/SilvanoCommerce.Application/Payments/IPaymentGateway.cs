namespace SilvanoCommerce.Application.Payments;

/// <summary>
/// One payment gateway (PayFast, Yoco…). Shoppers pay on the gateway's own hosted page, so card details never reach
/// this platform; the gateway then confirms the payment server-to-server. Each adapter owns its gateway's API, signing
/// and verification rules, and says which credentials it needs; the policy (which order, how much, what happens once
/// paid) stays in <see cref="PaymentService"/>. A store connects its own account with each gateway (ADR-016, ADR-020).
/// </summary>
public interface IPaymentGateway
{
    /// <summary>The name stored on orders and connections, e.g. "PayFast". Also the notification route's last segment (lower-cased).</summary>
    string Provider { get; }

    /// <summary>What shoppers and owners see, e.g. "PayFast" or "Yoco (card, Apple Pay, Google Pay)".</summary>
    string DisplayName { get; }

    /// <summary>The values the owner enters to connect, in the order the form shows them.</summary>
    IReadOnlyList<CredentialField> CredentialFields { get; }

    /// <summary>
    /// Checks the owner's values and tests them against the gateway, registering a webhook at <paramref name="notifyUrl"/>
    /// when the gateway needs one. Throws <see cref="System.ComponentModel.DataAnnotations.ValidationException"/> with a
    /// message for the owner when the values are wrong or the gateway refuses them.
    /// </summary>
    Task<GatewayConnection> ConnectAsync(
        IReadOnlyDictionary<string, string?> values,
        string notifyUrl,
        CancellationToken cancellationToken = default);

    /// <summary>Undoes what <see cref="ConnectAsync"/> set up at the gateway (e.g. deletes the webhook). Best effort.</summary>
    Task DisconnectAsync(GatewayCredentials credentials, string? webhookId, CancellationToken cancellationToken = default);

    /// <summary>Where to send the shopper to pay for an order.</summary>
    Task<PaymentCheckout> CreateCheckoutAsync(PaymentRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Which order a notification is about, read before verifying it (the store's credentials are needed to verify):
    /// our order id (PayFast) or the gateway's checkout id (Yoco). Null when it names neither.
    /// </summary>
    NotificationSubject? Identify(GatewayNotification notification);

    /// <summary>
    /// Checks a notification really came from the gateway for this store's account. Never throws for a bad
    /// notification (returns a rejection); throws only when the gateway itself can't be reached, so the gateway retries.
    /// </summary>
    Task<PaymentNotification> VerifyAsync(
        GatewayNotification notification,
        GatewayCredentials credentials,
        CancellationToken cancellationToken = default);
}

/// <summary>One value an owner enters to connect a gateway. Secret values are encrypted and never shown again.</summary>
public record CredentialField(string Name, string Label, bool Secret, bool Required, string? Help = null);

/// <summary>A connection's decrypted values (settings and secrets together), for the adapter only.</summary>
public record GatewayCredentials(IReadOnlyDictionary<string, string> Values)
{
    public string? Get(string name) => Values.TryGetValue(name, out var value) ? value : null;

    public string Require(string name) =>
        Get(name) ?? throw new InvalidOperationException($"The payment connection has no '{name}'.");
}

/// <summary>
/// What a successful connect stores: <see cref="Settings"/> as entered (shown back to the owner), <see cref="Secrets"/>
/// encrypted (including anything the gateway handed back, such as a webhook signing secret).
/// </summary>
public record GatewayConnection(
    Dictionary<string, string> Settings,
    Dictionary<string, string> Secrets,
    string? WebhookId = null);

/// <summary>A notification exactly as received: the raw body (signatures cover it byte for byte) and the headers, names lower-cased.</summary>
public record GatewayNotification(string Body, IReadOnlyDictionary<string, string> Headers)
{
    public string? Header(string name) => Headers.TryGetValue(name.ToLowerInvariant(), out var value) ? value : null;
}

/// <summary>The order a notification names: by our id, or by the gateway's checkout id.</summary>
public record NotificationSubject(Guid? OrderId, string? CheckoutId);

public record PaymentUrls(string ReturnUrl, string CancelUrl, string NotifyUrl);

public record PaymentRequest(
    Guid OrderId,
    decimal Amount,
    string ItemName,
    string BuyerName,
    string BuyerEmail,
    PaymentUrls Urls,
    GatewayCredentials Credentials);

/// <summary>A form field in the order the gateway expects (the signature depends on it).</summary>
public record PaymentField(string Name, string Value);

/// <summary>
/// Where the browser sends the shopper to pay. <see cref="Method"/> "post": submit <see cref="Fields"/> to
/// <see cref="ActionUrl"/> as a form (PayFast). "redirect": go to <see cref="ActionUrl"/> (Yoco, whose checkout we
/// created server-side). <see cref="CheckoutId"/> is the gateway's id for it, kept on the order, not sent to browsers.
/// </summary>
public record PaymentCheckout(
    string Provider,
    string ActionUrl,
    List<PaymentField> Fields,
    string Method = PaymentCheckout.Post,
    [property: System.Text.Json.Serialization.JsonIgnore] string? CheckoutId = null)
{
    public const string Post = "post";
    public const string Redirect = "redirect";
}

public record PaymentNotification(
    bool Verified,
    Guid? OrderId,
    decimal? Amount,
    bool Completed,
    string? Reference,
    string? RejectionReason)
{
    public static PaymentNotification Rejected(string reason) => new(false, null, null, false, null, reason);
}

/// <summary>Couldn't start the payment at the gateway (it's down or refused the checkout). The order is released.</summary>
public class PaymentUnavailableException(string message, Exception? inner = null) : Exception(message, inner);
