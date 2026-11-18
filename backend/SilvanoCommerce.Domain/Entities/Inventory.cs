
namespace SilvanoCommerce.Domain.Entities
{
    public class Inventory : IStoreOwned
    {
        public Guid Id { get; set; }
        public Guid StoreId { get; set; }
        public Guid ProductVariantId { get; set; }
        public int Quantity { get; set; }
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Changes on every update of this row (Postgres xmin). A save made from an older read fails, so two orders can't
        /// both take the last unit, and two stock changes can't overwrite each other.
        /// </summary>
        public uint Version { get; set; }

        public ProductVariant ProductVariant { get; set; } = null!;
    }
}
