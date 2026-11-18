
namespace SilvanoCommerce.Domain.Entities
{
    public class Product : IStoreOwned
    {
        public Guid Id { get; set; }
        public Guid StoreId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public Guid CategoryId { get; set; }
        public decimal BasePrice { get; set; }
        public string? ImageUrl { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>The drop this product is part of, if any (at most one).</summary>
        public Guid? DropId { get; set; }

        public Category Category { get; set; } = null!;
        public Drop? Drop { get; set; }
        public ICollection<ProductVariant> Variants { get; set; } = [];

    }
}