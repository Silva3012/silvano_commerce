using System.ComponentModel.DataAnnotations;

namespace SilvanoCommerce.Application.Orders;

public record CreateOrderRequest(
    [Required, MaxLength(200)] string CustomerName,
    [Required, EmailAddress, MaxLength(320)] string CustomerEmail,
    [Required, MinLength(1)] List<CreateOrderItemRequest> Items,
    // Required: the store needs a way to reach the shopper about the order. Normalised to +27… (PhoneNumbers).
    string? Phone,
    // The shopper ticked "send me news and offers". Leaving it unticked never removes consent given before.
    bool MarketingConsent = false,
    // Collect or deliver. Left out (older API callers), the order is for collection if the store offers it.
    FulfilmentRequest? Fulfilment = null,
    // The ?ch= tag from the link the shopper followed (whatsapp, instagram, tiktok…); none means Web.
    string? Channel = null,
    // The gateway the shopper chose (a provider from GET /api/payments/methods). Left out: the store's first.
    string? PaymentProvider = null
);

public record CreateOrderItemRequest(
    Guid ProductVariantId,
    [Range(1, int.MaxValue)] int Quantity
);
