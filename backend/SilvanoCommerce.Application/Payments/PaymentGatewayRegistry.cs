namespace SilvanoCommerce.Application.Payments;

/// <summary>The gateway names stored on orders and connections.</summary>
public static class PaymentProviders
{
    public const string PayFast = "PayFast";
    public const string Yoco = "Yoco";

    /// <summary>
    /// PayFast's shared public sandbox merchant from its SDK examples. PayFast's sandbox now rejects payments signed for
    /// it (anyone can change a shared account's settings), so stores connect their own free sandbox account instead.
    /// </summary>
    public const string PayFastSharedTestMerchantId = "10000100";
}

/// <summary>Every gateway adapter the platform has, found by provider name (any case).</summary>
public class PaymentGatewayRegistry(IEnumerable<IPaymentGateway> gateways)
{
    private readonly List<IPaymentGateway> _gateways = gateways.ToList();

    /// <summary>In the order they're registered, which is the order the admin page lists them.</summary>
    public IReadOnlyList<IPaymentGateway> All => _gateways;

    public IPaymentGateway? Find(string? provider) =>
        provider is null ? null : _gateways.FirstOrDefault(g => string.Equals(g.Provider, provider, StringComparison.OrdinalIgnoreCase));
}
