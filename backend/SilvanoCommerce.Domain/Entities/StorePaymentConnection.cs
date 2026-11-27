namespace SilvanoCommerce.Domain.Entities
{
    /// <summary>
    /// A payment gateway account a store has connected (PayFast, Yoco…). A store can connect several, at most one per
    /// gateway, and shoppers choose between them at checkout. Money is paid straight into the store's own gateway
    /// account; the platform only creates the checkout and receives the gateway's confirmation (ADR-016, ADR-020).
    /// </summary>
    public class StorePaymentConnection : IStoreOwned
    {
        public Guid Id { get; set; }
        public Guid StoreId { get; set; }
        /// <summary>The gateway's name, e.g. "PayFast" or "Yoco" (the same value is stored on orders).</summary>
        public string Provider { get; set; } = string.Empty;
        /// <summary>The non-secret values the owner entered (e.g. a merchant id), as a JSON object of strings.</summary>
        public string Settings { get; set; } = "{}";
        /// <summary>The secret values (keys, passphrases, webhook signing secrets) as a JSON object of strings, each one encrypted on its own.</summary>
        public string Secrets { get; set; } = "{}";
        /// <summary>The gateway's id for the webhook registered for this connection, when the gateway needs one.</summary>
        public string? WebhookId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
