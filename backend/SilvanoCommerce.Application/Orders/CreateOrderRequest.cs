using System.ComponentModel.DataAnnotations;

namespace SilvanoCommerce.Application.Orders;

public record CreateOrderRequest(
    [Required, MaxLength(200)] string CustomerName,
    [Required, EmailAddress, MaxLength(320)] string CustomerEmail,
    [Required, MinLength(1)] List<CreateOrderItemRequest> Items,
    // The shopper ticked "send me news and offers". Leaving it unticked never removes consent given before.
    bool MarketingConsent = false,
    // Collect or deliver. Left out (older API callers), the order is for collection if the store offers it.
    FulfilmentRequest? Fulfilment = null
);

public record CreateOrderItemRequest(
    Guid ProductVariantId,
    [Range(1, int.MaxValue)] int Quantity
);
