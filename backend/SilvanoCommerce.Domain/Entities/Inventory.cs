
namespace SilvanoCommerce.Domain.Entities
{
    public class Inventory : IStoreOwned
    {
        public Guid Id { get; set; }
        public Guid StoreId { get; set; }
        public Guid ProductVariantId { get; set; }
        public int Quantity { get; set; }
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public ProductVariant ProductVariant { get; set; } = null!;
    }
}
