namespace SilvanoCommerce.Domain.Entities
{
    public class StoreSettings : IStoreOwned
    {
        public Guid Id { get; set; }
        public Guid StoreId { get; set; }
        public string StoreName { get; set; } = string.Empty;
        public string HeroEyebrow { get; set; } = string.Empty;
        public string HeroHeadline { get; set; } = string.Empty;
        public string HeroSubtext { get; set; } = string.Empty;
        public string SearchPlaceholder { get; set; } = string.Empty;
        public string BusinessDescription { get; set; } = string.Empty;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
