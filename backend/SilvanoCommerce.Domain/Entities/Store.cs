namespace SilvanoCommerce.Domain.Entities
{
    /// <summary>One tenant: a store on the platform. Every business row belongs to exactly one store.</summary>
    public class Store
    {
        public Guid Id { get; set; }
        public string Slug { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public StoreStatus Status { get; set; } = StoreStatus.Active;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
