namespace SilvanoCommerce.Domain.Entities
{
    /// <summary>
    /// A named group of products a store sells together, with an optional date and place: an event and its tickets,
    /// a product launch, a seasonal collection. A product belongs to at most one drop. The drop's buyers (anyone with a
    /// completed order for one of its products) are the audience the store can reach afterwards.
    /// </summary>
    public class Drop : IStoreOwned
    {
        public Guid Id { get; set; }
        public Guid StoreId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        /// <summary>When it happens or opens, in UTC. Optional: a collection may have no date.</summary>
        public DateTime? StartsAt { get; set; }
        public string? Location { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<Product> Products { get; set; } = [];
    }
}
