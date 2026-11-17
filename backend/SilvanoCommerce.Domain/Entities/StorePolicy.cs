namespace SilvanoCommerce.Domain.Entities
{
    public enum StorePolicyKind
    {
        Privacy,
        Returns,
        Terms,
    }

    /// <summary>
    /// One of a store's published policies (privacy, returns and refunds, terms). At most one of each per store; a
    /// policy only exists once the owner has published it, so nothing is ever shown in a store's name by default.
    /// The body is plain text with light formatting ("## " headings, "- " bullets), never HTML.
    /// </summary>
    public class StorePolicy : IStoreOwned
    {
        public Guid Id { get; set; }
        public Guid StoreId { get; set; }
        public StorePolicyKind Kind { get; set; }
        public string Body { get; set; } = string.Empty;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
