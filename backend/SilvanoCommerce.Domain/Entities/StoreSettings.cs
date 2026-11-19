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

        /// <summary>
        /// The product whose photo the hero shows. Null (or a product that's hidden or has no photo) means the hero
        /// picks one of the store's photos itself. No foreign key, for the same reason as the spotlight.
        /// </summary>
        public Guid? HeroProductId { get; set; }

        /// <summary>
        /// What the storefront calls drops (for example "Events" or "Collections"): the header and footer link, the
        /// drops page and the homepage section. Null means the default, "Drops".
        /// </summary>
        public string? DropsLabel { get; set; }

        // How shoppers reach the store, shown in the storefront footer. All optional.
        public string? ContactEmail { get; set; }
        public string? ContactPhone { get; set; }
        public string? WhatsAppNumber { get; set; }
        public string? Address { get; set; }
        public string? InstagramUrl { get; set; }
        public string? FacebookUrl { get; set; }
        public string? TikTokUrl { get; set; }
        public string? YouTubeUrl { get; set; }

        // How shoppers can get their orders: the store arranges collection and delivery itself. At least one stays on.
        public bool OffersCollection { get; set; } = true;
        public bool OffersDelivery { get; set; } = true;
        /// <summary>Where and when to collect, shown at checkout and in the confirmation email. Optional.</summary>
        public string? CollectionDetails { get; set; }
        /// <summary>What to expect from delivery (areas, timing, how the store gets in touch). Optional.</summary>
        public string? DeliveryDetails { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
