namespace SilvanoCommerce.Domain.Entities
{
    /// <summary>
    /// Whether an order has been paid, kept apart from its fulfilment <see cref="OrderStatus"/>. Orders from a store
    /// without a payment gateway are <see cref="NotRequired"/> (placed as test orders, nothing to pay).
    /// </summary>
    public enum PaymentStatus
    {
        NotRequired,
        AwaitingPayment,
        Paid,
    }
}
