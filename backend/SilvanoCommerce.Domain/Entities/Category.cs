
namespace SilvanoCommerce.Domain.Entities
{
    public class Category : IStoreOwned
    {
        public Guid Id { get; set; }
        public Guid StoreId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool? IsActive { get; set; }
        public ICollection<Product> Products { get; set; } = [];
    }
}