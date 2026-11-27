using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SilvanoCommerce.Application.Payments;

namespace SilvanoCommerce.Infrastructure.Payments;

public class YocoOptions
{
    public const string SectionName = "Payments:Yoco";

    /// <summary>Yoco's Checkout API host. Only test keys are accepted during the beta, so no real money moves.</summary>
    public string BaseUrl { get; set; } = DefaultBaseUrl;

    public const string DefaultBaseUrl = "https://payments.yoco.com";
}

/// <summary>
/// Yoco's Checkout API. Unlike PayFast, the checkout is created server-side with the store's secret key, and the
/// shopper is redirected to the page Yoco returns. Yoco confirms payments by webhook, registered per store when it
/// connects (the webhook receives every payment on that Yoco account, so events are matched by the checkout id kept
/// on the order, and anything else is ignored). Webhooks are signed the Standard Webhooks way: HMAC-SHA256 over
/// "{webhook-id}.{webhook-timestamp}.{raw body}" with the base64 secret after "whsec_" (ADR-020).
/// </summary>
public class YocoGateway(HttpClient http, IOptions<YocoOptions> options, TimeProvider clock) : IPaymentGateway
{
    /// <summary>How old a webhook's timestamp may be (either way) before it's refused as a possible replay.</summary>
    public static readonly TimeSpan TimestampTolerance = TimeSpan.FromMinutes(3);

    /// <summary>Yoco's smallest payment, in cents (R2.00).</summary>
    public const int MinimumAmountCents = 200;

    private const string TestKeyPrefix = "sk_test_";
    private const string LiveKeyPrefix = "sk_live_";

    public string Provider => PaymentProviders.Yoco;

    public string DisplayName => "Yoco";

    public IReadOnlyList<CredentialField> CredentialFields { get; } =
    [
        new("secretKey", "Secret key", Secret: true, Required: true,
            "Your test secret key from the Yoco app or portal. It starts with sk_test_."),
    ];

    private string BaseUrl => options.Value.BaseUrl.TrimEnd('/');

    public async Task<GatewayConnection> ConnectAsync(
        IReadOnlyDictionary<string, string?> values, string notifyUrl, CancellationToken cancellationToken = default)
    {
        var secretKey = values.GetValueOrDefault("secretKey")?.Trim() ?? "";
        if (secretKey.StartsWith(LiveKeyPrefix, StringComparison.Ordinal))
            throw new ValidationException("During the beta only Yoco test keys work (they start with sk_test_), so no real money moves.");
        if (!secretKey.StartsWith(TestKeyPrefix, StringComparison.Ordinal) || secretKey.Length > 200 || secretKey.Any(char.IsWhiteSpace))
            throw new ValidationException("Enter your Yoco test secret key. It starts with sk_test_.");

        // Registering the webhook is also the key's test: Yoco refuses it for a wrong key.
        using var request = Request(HttpMethod.Post, "/api/webhooks", secretKey);
        request.Content = JsonContent.Create(new { name = "Silvano Commerce", url = notifyUrl });
        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException)
        {
            throw new ValidationException("Couldn't reach Yoco just now. Try again in a moment.");
        }

        using (response)
        {
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                throw new ValidationException("Yoco didn't accept that secret key. Check you copied the whole test secret key.");
            if (!response.IsSuccessStatusCode)
                throw new ValidationException($"Yoco refused to connect: {await ErrorMessage(response, cancellationToken)}");

            var webhook = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
            var webhookId = String(webhook, "id");
            var webhookSecret = String(webhook, "secret");
            if (webhookId is null || webhookSecret is null)
                throw new ValidationException("Yoco didn't return a webhook to confirm payments with. Try again.");

            return new GatewayConnection(
                // Shown to the owner so they can tell which key is connected, never the key itself.
                new Dictionary<string, string> { ["keyEnding"] = secretKey[^4..] },
                new Dictionary<string, string> { ["secretKey"] = secretKey, ["webhookSecret"] = webhookSecret },
                webhookId);
        }
    }

    public async Task DisconnectAsync(GatewayCredentials credentials, string? webhookId, CancellationToken cancellationToken = default)
    {
        if (webhookId is null || credentials.Get("secretKey") is not { } secretKey)
        {
            return;
        }
        using var request = Request(HttpMethod.Delete, $"/api/webhooks/{Uri.EscapeDataString(webhookId)}", secretKey);
        using var response = await http.SendAsync(request, cancellationToken);
        if (response.StatusCode != HttpStatusCode.NotFound)
        {
            response.EnsureSuccessStatusCode();
        }
    }

    public async Task<PaymentCheckout> CreateCheckoutAsync(PaymentRequest payment, CancellationToken cancellationToken = default)
    {
        var amountCents = (long)Math.Round(payment.Amount * 100m, MidpointRounding.AwayFromZero);
        if (amountCents < MinimumAmountCents)
            throw new PaymentUnavailableException("Yoco only takes payments of R2.00 or more. Choose another way to pay.");

        using var request = Request(HttpMethod.Post, "/api/checkouts", payment.Credentials.Require("secretKey"));
        // The same order never gets two Yoco checkouts, even if this call is retried.
        request.Headers.Add("Idempotency-Key", payment.OrderId.ToString());
        request.Content = JsonContent.Create(new
        {
            amount = amountCents,
            currency = "ZAR",
            successUrl = payment.Urls.ReturnUrl,
            cancelUrl = payment.Urls.CancelUrl,
            failureUrl = payment.Urls.CancelUrl,
            metadata = new { orderId = payment.OrderId.ToString(), description = payment.ItemName },
        });

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            throw new PaymentUnavailableException("We couldn't reach Yoco just now. Please try again in a moment.", ex);
        }
        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new PaymentUnavailableException(
                    "Yoco couldn't start the payment. Please try again, or choose another way to pay.",
                    new HttpRequestException($"Yoco answered {(int)response.StatusCode}: {await ErrorMessage(response, cancellationToken)}"));
            }
            var checkout = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
            var id = String(checkout, "id");
            var redirectUrl = String(checkout, "redirectUrl");
            if (id is null || redirectUrl is null || !Uri.TryCreate(redirectUrl, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps)
                throw new PaymentUnavailableException("Yoco couldn't start the payment. Please try again, or choose another way to pay.");

            return new PaymentCheckout(Provider, redirectUrl, [], PaymentCheckout.Redirect, id);
        }
    }

    public NotificationSubject? Identify(GatewayNotification notification)
    {
        if (!TryParse(notification.Body, out var root) || Property(root, "payload") is not { } payload
            || Property(payload, "metadata") is not { } metadata)
        {
            return null;
        }
        if (String(metadata, "checkoutId") is { Length: > 0 } checkoutId)
        {
            return new NotificationSubject(null, checkoutId);
        }
        return Guid.TryParse(String(metadata, "orderId"), out var orderId) ? new NotificationSubject(orderId, null) : null;
    }

    public Task<PaymentNotification> VerifyAsync(
        GatewayNotification notification, GatewayCredentials credentials, CancellationToken cancellationToken = default) =>
        Task.FromResult(Verify(notification, credentials));

    private PaymentNotification Verify(GatewayNotification notification, GatewayCredentials credentials)
    {
        var id = notification.Header("webhook-id");
        var timestamp = notification.Header("webhook-timestamp");
        var signatures = notification.Header("webhook-signature");
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(timestamp) || string.IsNullOrEmpty(signatures))
            return PaymentNotification.Rejected("missing webhook signature headers");

        if (!long.TryParse(timestamp, out var seconds))
            return PaymentNotification.Rejected("bad webhook timestamp");
        var sent = DateTimeOffset.FromUnixTimeSeconds(Math.Clamp(seconds, 0, 253402300799));
        if ((clock.GetUtcNow() - sent).Duration() > TimestampTolerance)
            return PaymentNotification.Rejected("webhook timestamp too far from now (possible replay)");

        if (!VerifySignature(id, timestamp, notification.Body, signatures, credentials.Get("webhookSecret")))
            return PaymentNotification.Rejected("signature doesn't match");

        if (!TryParse(notification.Body, out var root) || Property(root, "payload") is not { } payload)
            return PaymentNotification.Rejected("not a Yoco event");

        // A live payment can't be one of ours during the beta: only test keys connect.
        if (String(payload, "mode") is { } mode && !string.Equals(mode, "test", StringComparison.OrdinalIgnoreCase))
            return PaymentNotification.Rejected($"payment in {mode} mode");

        decimal? amount = Property(payload, "amount") is { ValueKind: JsonValueKind.Number } cents && cents.TryGetInt64(out var value)
            ? value / 100m
            : null;

        return new PaymentNotification(
            Verified: true,
            OrderId: null,
            Amount: amount,
            Completed: String(root, "type") == "payment.succeeded",
            Reference: String(payload, "id"),
            RejectionReason: null);
    }

    /// <summary>The Standard Webhooks signature check: any one of the space-separated "v1,{base64}" values may match.</summary>
    public static bool VerifySignature(string id, string timestamp, string body, string signatureHeader, string? secret)
    {
        if (string.IsNullOrEmpty(secret))
            return false;
        byte[] key;
        try
        {
            key = Convert.FromBase64String(secret.StartsWith("whsec_", StringComparison.Ordinal) ? secret["whsec_".Length..] : secret);
        }
        catch (FormatException)
        {
            return false;
        }

        var expected = Encoding.ASCII.GetBytes(Sign(key, id, timestamp, body));
        foreach (var part in signatureHeader.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var pieces = part.Split(',', 2);
            if (pieces.Length == 2 && pieces[0] == "v1"
                && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(pieces[1]), expected))
            {
                return true;
            }
        }
        return false;
    }

    public static string Sign(byte[] key, string id, string timestamp, string body) =>
        Convert.ToBase64String(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes($"{id}.{timestamp}.{body}")));

    private HttpRequestMessage Request(HttpMethod method, string path, string secretKey)
    {
        var request = new HttpRequestMessage(method, $"{BaseUrl}{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secretKey);
        return request;
    }

    private static async Task<string> ErrorMessage(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (TryParse(body, out var root))
        {
            var message = String(root, "displayMessage") ?? String(root, "errorMessage") ?? String(root, "message") ?? String(root, "description");
            if (message is not null)
                return message.Length > 200 ? message[..200] : message;
        }
        return $"status {(int)response.StatusCode}";
    }

    private static bool TryParse(string json, out JsonElement root)
    {
        try
        {
            root = JsonDocument.Parse(json).RootElement.Clone();
            return root.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException)
        {
            root = default;
            return false;
        }
    }

    private static JsonElement? Property(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) ? value : null;

    private static string? String(JsonElement element, string name) =>
        Property(element, name) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;
}
