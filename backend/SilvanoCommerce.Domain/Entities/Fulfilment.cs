namespace SilvanoCommerce.Domain.Entities
{
    /// <summary>
    /// How the shopper gets their order. The store arranges (and pays for) delivery itself: there's no fee or courier in
    /// the platform, so this never changes the order's total.
    /// </summary>
    public enum FulfilmentMethod
    {
        Collection,
        Delivery,
    }

    /// <summary>
    /// How far the store has got with getting the order to the shopper, kept apart from <see cref="OrderStatus"/> and
    /// <see cref="PaymentStatus"/>. A collection order goes Unfulfilled, ReadyForCollection, Delivered (collected); a
    /// delivery order goes Unfulfilled, Shipped, Delivered.
    /// </summary>
    public enum FulfilmentStatus
    {
        Unfulfilled,
        ReadyForCollection,
        Shipped,
        Delivered,
    }

    /// <summary>
    /// A South African delivery address, as the shopper typed it at checkout (tidied and checked). Stored in columns on
    /// the order: it's a snapshot of where this order goes, not the customer's address book.
    /// </summary>
    public class DeliveryAddress
    {
        public string Line1 { get; set; } = string.Empty;
        /// <summary>Complex, building or unit; optional.</summary>
        public string? Line2 { get; set; }
        public string Suburb { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string Province { get; set; } = string.Empty;
        public string PostalCode { get; set; } = string.Empty;
    }
}
