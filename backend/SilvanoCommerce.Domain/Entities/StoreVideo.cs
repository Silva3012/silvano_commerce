namespace SilvanoCommerce.Domain.Entities
{
    /// <summary>
    /// A YouTube video shown on a store's storefront. Videos are embedded from YouTube, never uploaded: only the
    /// validated 11-character video id is stored, never a URL or embed HTML (ADR-017).
    /// </summary>
    public class StoreVideo : IStoreOwned
    {
        public Guid Id { get; set; }
        public Guid StoreId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string YouTubeVideoId { get; set; } = string.Empty;
        public int DisplayOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
