
namespace SilvanoCommerce.Domain.Entities
{
    public class Order : IStoreOwned
    {
        public Guid Id { get; set; }
        public Guid StoreId { get; set; }
        public Guid CustomerId { get; set; }
        public OrderStatus Status { get; set; } = OrderStatus.Pending;
        public decimal TotalAmount { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public Customer Customer { get; set; } = null!;
        public ICollection<OrderItem> Items { get; set; } = [];
    }
}
