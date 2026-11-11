namespace SilvanoCommerce.Application.Payments;

/// <summary>
/// One payment gateway (PayFast for the beta). Shoppers pay on the gateway's own hosted page, so card details never
/// reach this platform; the gateway then confirms the payment server-to-server. Each adapter owns its gateway's
/// signing and verification rules; the policy (which order, how much, what happens once paid) stays in
/// <see cref="PaymentService"/>. See ADR-016.
/// </summary>
public interface IPaymentGateway
{
    /// <summary>The name stored on orders and settings, e.g. "PayFast".</summary>
    string Provider { get; }

    /// <summary>The signed form the shopper's browser posts to the gateway's payment page.</summary>
    PaymentCheckout CreateCheckout(PaymentRequest request);

    /// <summary>The order a notification is about, read before verifying it (the store's credentials are needed to verify).</summary>
    Guid? ReadOrderId(IReadOnlyList<KeyValuePair<string, string>> notification);

    /// <summary>
    /// Checks a notification really came from the gateway for this store's account. Never throws for a bad
    /// notification (returns a rejection); throws only when the gateway itself can't be reached, so the gateway retries.
    /// </summary>
    Task<PaymentNotification> VerifyAsync(
        IReadOnlyList<KeyValuePair<string, string>> notification,
        GatewayCredentials credentials,
        CancellationToken cancellationToken = default);
}

public record GatewayCredentials(string MerchantId, string MerchantKey, string? Passphrase);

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

/// <summary>Where the browser sends the shopper to pay: a POST of <see cref="Fields"/> to <see cref="ActionUrl"/>.</summary>
public record PaymentCheckout(string Provider, string ActionUrl, List<PaymentField> Fields);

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
