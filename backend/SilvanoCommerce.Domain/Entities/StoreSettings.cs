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

        /// <summary>
        /// The homepage sections in display order (keys such as "hero", "videos"). Null means the default layout,
        /// so stores that never chose one keep the original homepage.
        /// </summary>
        public List<string>? HomepageSections { get; set; }

        /// <summary>The product shown large in the "spotlight" section. No foreign key: a deleted or hidden product just hides the section.</summary>
        public Guid? SpotlightProductId { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
