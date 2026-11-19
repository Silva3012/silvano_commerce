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
    OrderFulfilmentDto? Fulfilment = null
);
