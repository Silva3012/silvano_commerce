
namespace SilvanoCommerce.Domain.Entities
{
    public class Order : IStoreOwned
    {
        public Guid Id { get; set; }
        public Guid StoreId { get; set; }
        public Guid CustomerId { get; set; }
        public OrderStatus Status { get; set; } = OrderStatus.Pending;
        public decimal TotalAmount { get; set; }
        public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.NotRequired;
        /// <summary>The gateway the order is paid through (e.g. "PayFast"); null when no payment is required.</summary>
        public string? PaymentProvider { get; set; }
        /// <summary>The gateway's own id for the payment, from its confirmation.</summary>
        public string? PaymentReference { get; set; }
        public DateTime? PaidAt { get; set; }

        /// <summary>Collect or deliver; null only for orders placed before shoppers could choose.</summary>
        public FulfilmentMethod? FulfilmentMethod { get; set; }
        /// <summary>Where to deliver; only for delivery orders.</summary>
        public DeliveryAddress? DeliveryAddress { get; set; }
        /// <summary>The shopper's note for the store, e.g. a preferred Pudo locker or a gate code.</summary>
        public string? FulfilmentNote { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public Customer Customer { get; set; } = null!;
        public ICollection<OrderItem> Items { get; set; } = [];
    }
}
