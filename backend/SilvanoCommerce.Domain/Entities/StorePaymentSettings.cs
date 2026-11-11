namespace SilvanoCommerce.Domain.Entities
{
    /// <summary>
    /// The payment gateway account a store has connected (one per store). Money is paid straight into the store's own
    /// gateway account; the platform only creates the checkout and receives the gateway's confirmation (ADR-016).
    /// The secret fields hold encrypted values, never the plain credentials.
    /// </summary>
    public class StorePaymentSettings : IStoreOwned
    {
        public Guid Id { get; set; }
        public Guid StoreId { get; set; }
        public string Provider { get; set; } = string.Empty;
        public string MerchantId { get; set; } = string.Empty;
        public string ProtectedMerchantKey { get; set; } = string.Empty;
        /// <summary>Encrypted; null when the gateway account has no passphrase set.</summary>
        public string? ProtectedPassphrase { get; set; }
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
