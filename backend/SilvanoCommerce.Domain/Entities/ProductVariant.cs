
namespace SilvanoCommerce.Domain.Entities
{
    public class ProductVariant : IStoreOwned
    {
        public Guid Id { get; set; }
        public Guid StoreId { get; set; }
        public Guid ProductId { get; set; }
        public string Sku { get; set; } = string.Empty;
        public string? Length { get; set; }
        public string? Colour { get; set; }
        public string? Texture { get; set; }
        /// <summary>Clothing/shoe/item size as the store labels it (e.g. "M", "10", "500g").</summary>
        public string? Size { get; set; }
        public decimal Price { get; set; }
        public bool IsActive { get; set; } = true;

        public Product Product { get; set; } = null!;
        public Inventory? Inventory { get; set; }
    }
}
