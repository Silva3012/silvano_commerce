using SilvanoCommerce.Application.Payments;

namespace SilvanoCommerce.Application.Orders;

public record OrderDto(
    Guid Id,
    Guid CustomerId,
    string CustomerName,
    string CustomerEmail,
    string Status,
    decimal TotalAmount,
    DateTime CreatedAt,
    List<OrderItemDto> Items,
    string PaymentStatus = nameof(Domain.Entities.PaymentStatus.NotRequired),
    DateTime? PaidAt = null,
    // Only on the response to placing an order that needs paying: where to send the shopper to pay.
    PaymentCheckout? Payment = null,
    // How the order reaches the shopper; null only for orders placed before shoppers could choose.
    OrderFulfilmentDto? Fulfilment = null,
    // How far the store has got with it (Unfulfilled, ReadyForCollection, Shipped, Delivered) and tracking when shipped.
    string FulfilmentStatus = nameof(Domain.Entities.FulfilmentStatus.Unfulfilled),
    string? TrackingNumber = null,
    string? TrackingUrl = null,
    DateTime? FulfilmentUpdatedAt = null,
    // Only on the shopper's own orders (their account): the key for that order's status page.
    string? StatusKey = null,
    // The phone given with this order (+27…), and where the shopper came from (Web, WhatsApp, Instagram, TikTok, Other).
    string? CustomerPhone = null,
    string Channel = nameof(Domain.Entities.SalesChannel.Web),
    // The gateway the order is (to be) paid through, e.g. "PayFast" or "Yoco"; null for test orders.
    string? PaymentProvider = null
);
