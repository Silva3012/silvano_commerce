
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
        /// <summary>The gateway's id for the checkout it created (Yoco), which its confirmation names; null for gateways that name our order id (PayFast).</summary>
        public string? PaymentCheckoutId { get; set; }
        public DateTime? PaidAt { get; set; }

        /// <summary>Collect or deliver; null only for orders placed before shoppers could choose.</summary>
        public FulfilmentMethod? FulfilmentMethod { get; set; }
        /// <summary>Where to deliver; only for delivery orders.</summary>
        public DeliveryAddress? DeliveryAddress { get; set; }
        /// <summary>The shopper's note for the store, e.g. a preferred Pudo locker or a gate code.</summary>
        public string? FulfilmentNote { get; set; }

        /// <summary>How far the store has got with getting the order to the shopper.</summary>
        public FulfilmentStatus FulfilmentStatus { get; set; } = FulfilmentStatus.Unfulfilled;
        /// <summary>The courier's tracking number and page, for shipped orders. Both optional.</summary>
        public string? TrackingNumber { get; set; }
        public string? TrackingUrl { get; set; }
        /// <summary>When the fulfilment status last changed.</summary>
        public DateTime? FulfilmentUpdatedAt { get; set; }

        /// <summary>The phone number given for this order (international form), so a later change doesn't rewrite it.</summary>
        public string? Phone { get; set; }
        /// <summary>Where the shopper came from, from the link they followed (?ch=). A hint for the owner, not a rule.</summary>
        public SalesChannel Channel { get; set; } = SalesChannel.Web;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public Customer Customer { get; set; } = null!;
        public ICollection<OrderItem> Items { get; set; } = [];
    }
}
