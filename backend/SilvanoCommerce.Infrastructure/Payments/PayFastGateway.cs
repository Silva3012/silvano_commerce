using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using SilvanoCommerce.Application.Payments;

namespace SilvanoCommerce.Infrastructure.Payments;

public class PayFastOptions
{
    public const string SectionName = "Payments:PayFast";

    /// <summary>
    /// PayFast's host. The beta only ever uses the sandbox (no real money moves); Program.cs refuses anything else.
    /// </summary>
    public string BaseUrl { get; set; } = SandboxBaseUrl;

    public const string SandboxBaseUrl = "https://sandbox.payfast.co.za";
}

/// <summary>
/// PayFast's custom integration: the shopper's browser posts a signed form to PayFast's payment page, and PayFast
/// posts an ITN (Instant Transaction Notification) back to us. The rules below follow PayFast's own SDK
/// (github.com/Payfast/payfast-php-sdk, <c>Auth::generateSignature</c> and <c>Notification</c>):
/// <list type="bullet">
/// <item>Checkout: fields in PayFast's fixed order, empty ones left out, values trimmed and URL-encoded the way PHP's
/// <c>urlencode</c> does (spaces as '+', upper-case hex), then <c>&amp;passphrase=…</c>; the signature is the MD5 of that.</item>
/// <item>ITN: the posted fields in the order received, up to <c>signature</c>, encoded the same way (not trimmed), plus
/// the passphrase. Then the same string (without the passphrase) is posted to <c>/eng/query/validate</c>, which must
/// answer <c>VALID</c>.</item>
/// </list>
/// PayFast's source-IP check isn't done: behind Azure Container Apps' ingress the source address isn't reliable, and the
/// signature plus the server-side validate call already prove the ITN came from PayFast for this merchant (ADR-016).
/// </summary>
public partial class PayFastGateway(HttpClient http, IOptions<PayFastOptions> options) : IPaymentGateway
{
    public string Provider => PaymentProviders.PayFast;

    public string DisplayName => "PayFast";

    public IReadOnlyList<CredentialField> CredentialFields { get; } =
    [
        new("merchantId", "Merchant ID", Secret: false, Required: true, "The number on your PayFast dashboard."),
        new("merchantKey", "Merchant key", Secret: true, Required: true, "Next to the merchant ID on your dashboard."),
        new("passphrase", "Salt passphrase", Secret: true, Required: false,
            "The one you set under Settings → Developer Settings. Leave empty if you haven't set one."),
    ];

    private string BaseUrl => options.Value.BaseUrl.TrimEnd('/');

    public Task<GatewayConnection> ConnectAsync(
        IReadOnlyDictionary<string, string?> values, string notifyUrl, CancellationToken cancellationToken = default)
    {
        var merchantId = values.GetValueOrDefault("merchantId")?.Trim() ?? "";
        var merchantKey = values.GetValueOrDefault("merchantKey")?.Trim() ?? "";
        var passphrase = values.GetValueOrDefault("passphrase") is { } p && !string.IsNullOrWhiteSpace(p) ? p.Trim() : null;

        if (!MerchantIdPattern().IsMatch(merchantId))
            throw new ValidationException("Merchant ID must be the number shown in your PayFast account (digits only).");
        if (merchantId == PaymentProviders.PayFastSharedTestMerchantId)
            throw new ValidationException(
                "That's PayFast's shared test account, which PayFast no longer accepts payments for. Create your own free sandbox account at sandbox.payfast.co.za and use its details.");
        if (!MerchantKeyPattern().IsMatch(merchantKey))
            throw new ValidationException("Merchant key must be the letters and digits shown in your PayFast account.");
        if (passphrase is not null && passphrase.Length > 100)
            throw new ValidationException("Passphrase must be 100 characters or fewer.");

        // PayFast takes the notify URL on each checkout, so there's nothing to set up at PayFast.
        var secrets = new Dictionary<string, string> { ["merchantKey"] = merchantKey };
        if (passphrase is not null)
        {
            secrets["passphrase"] = passphrase;
        }
        return Task.FromResult(new GatewayConnection(new Dictionary<string, string> { ["merchantId"] = merchantId }, secrets));
    }

    public Task DisconnectAsync(GatewayCredentials credentials, string? webhookId, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<PaymentCheckout> CreateCheckoutAsync(PaymentRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult(CreateCheckout(request));

    public PaymentCheckout CreateCheckout(PaymentRequest request)
    {
        var (firstName, lastName) = SplitName(request.BuyerName);
        var candidates = new (string Name, string? Value)[]
        {
            ("merchant_id", request.Credentials.Require("merchantId")),
            ("merchant_key", request.Credentials.Require("merchantKey")),
            ("return_url", request.Urls.ReturnUrl),
            ("cancel_url", request.Urls.CancelUrl),
            ("notify_url", request.Urls.NotifyUrl),
            ("name_first", Limit(firstName, 100)),
            ("name_last", Limit(lastName, 100)),
            ("email_address", Limit(request.BuyerEmail, 100)),
            ("m_payment_id", request.OrderId.ToString()),
            ("amount", request.Amount.ToString("F2", CultureInfo.InvariantCulture)),
            ("item_name", Limit(request.ItemName, 100)),
        };

        var fields = candidates
            .Where(f => !string.IsNullOrWhiteSpace(f.Value))
            .Select(f => new PaymentField(f.Name, f.Value!.Trim()))
            .ToList();

        var signature = Md5(WithPassphrase(Join(fields.Select(f => (f.Name, f.Value))), request.Credentials.Get("passphrase")?.Trim()));
        fields.Add(new PaymentField("signature", signature));

        return new PaymentCheckout(Provider, $"{BaseUrl}/eng/process", fields);
    }

    public NotificationSubject? Identify(GatewayNotification notification) =>
        ReadOrderId(ParseForm(notification.Body)) is { } id ? new NotificationSubject(id, null) : null;

    public static Guid? ReadOrderId(IReadOnlyList<KeyValuePair<string, string>> notification) =>
        Guid.TryParse(Value(notification, "m_payment_id"), out var id) ? id : null;

    public Task<PaymentNotification> VerifyAsync(
        GatewayNotification notification, GatewayCredentials credentials, CancellationToken cancellationToken = default) =>
        // Parsed from the raw body, keeping the fields in the order PayFast sent them: the signature covers that order.
        VerifyAsync(ParseForm(notification.Body), credentials, cancellationToken);

    public async Task<PaymentNotification> VerifyAsync(
        IReadOnlyList<KeyValuePair<string, string>> notification,
        GatewayCredentials credentials,
        CancellationToken cancellationToken = default)
    {
        var received = Value(notification, "signature");
        if (string.IsNullOrEmpty(received))
        {
            return PaymentNotification.Rejected("no signature");
        }

        var signed = notification.TakeWhile(p => p.Key != "signature").Select(p => (p.Key, p.Value)).ToList();
        var paramString = Join(signed);
        var expected = Md5(WithPassphrase(paramString, credentials.Get("passphrase")));
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(received.ToLowerInvariant())))
        {
            return PaymentNotification.Rejected("signature doesn't match");
        }

        if (Value(notification, "merchant_id") != credentials.Get("merchantId"))
        {
            return PaymentNotification.Rejected("merchant doesn't match the store's PayFast account");
        }

        // Ask PayFast itself to confirm it sent this. A failure to reach PayFast throws, so PayFast retries later.
        using var content = new StringContent(paramString, Encoding.UTF8, "application/x-www-form-urlencoded");
        using var response = await http.PostAsync($"{BaseUrl}/eng/query/validate", content, cancellationToken);
        response.EnsureSuccessStatusCode();
        var answer = (await response.Content.ReadAsStringAsync(cancellationToken)).Trim();
        if (answer != "VALID")
        {
            return PaymentNotification.Rejected($"PayFast's validate call answered '{answer}'");
        }

        decimal? amount = decimal.TryParse(Value(notification, "amount_gross"), NumberStyles.Number, CultureInfo.InvariantCulture, out var gross)
            ? gross
            : null;

        return new PaymentNotification(
            Verified: true,
            OrderId: ReadOrderId(notification),
            Amount: amount,
            Completed: Value(notification, "payment_status") == "COMPLETE",
            Reference: Value(notification, "pf_payment_id"),
            RejectionReason: null);
    }

    /// <summary>PHP's <c>urlencode</c>, which PayFast signs with: letters, digits and <c>-_.</c> kept, spaces as '+', the rest as upper-case %XX of the UTF-8 bytes.</summary>
    public static string UrlEncode(string value)
    {
        var result = new StringBuilder(value.Length);
        foreach (var b in Encoding.UTF8.GetBytes(value))
        {
            var c = (char)b;
            if (c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_' or '.')
                result.Append(c);
            else if (c == ' ')
                result.Append('+');
            else
                result.Append('%').Append(b.ToString("X2"));
        }
        return result.ToString();
    }

    /// <summary>Parses a form-encoded body keeping the fields in the order they were sent (the ITN signature depends on it).</summary>
    public static List<KeyValuePair<string, string>> ParseForm(string body) =>
        body.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair =>
            {
                var parts = pair.Split('=', 2);
                return new KeyValuePair<string, string>(Decode(parts[0]), parts.Length > 1 ? Decode(parts[1]) : "");
            })
            .ToList();

    private static string Decode(string value) => Uri.UnescapeDataString(value.Replace('+', ' '));

    private static string Join(IEnumerable<(string Name, string Value)> fields) =>
        string.Join("&", fields.Select(f => $"{f.Name}={UrlEncode(f.Value)}"));

    private static string WithPassphrase(string paramString, string? passphrase) =>
        string.IsNullOrEmpty(passphrase) ? paramString : $"{paramString}&passphrase={UrlEncode(passphrase)}";

    private static string Md5(string value) =>
        Convert.ToHexStringLower(MD5.HashData(Encoding.UTF8.GetBytes(value)));

    private static string? Value(IReadOnlyList<KeyValuePair<string, string>> fields, string name) =>
        fields.FirstOrDefault(p => p.Key == name).Value;

    private static (string First, string Last) SplitName(string name)
    {
        var parts = name.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return (parts.ElementAtOrDefault(0) ?? "", parts.ElementAtOrDefault(1) ?? "");
    }

    private static string Limit(string value, int max) => value.Length <= max ? value : value[..max];

    [GeneratedRegex("^[0-9]{1,20}$")]
    private static partial Regex MerchantIdPattern();

    [GeneratedRegex("^[A-Za-z0-9]{1,50}$")]
    private static partial Regex MerchantKeyPattern();
}
