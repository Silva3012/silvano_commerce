using System.ComponentModel.DataAnnotations;

namespace SilvanoCommerce.Application.Orders;

public record CreateOrderRequest(
    [Required, MaxLength(200)] string CustomerName,
    [Required, EmailAddress, MaxLength(320)] string CustomerEmail,
    [Required, MinLength(1)] List<CreateOrderItemRequest> Items
);

public record CreateOrderItemRequest(
    Guid ProductVariantId,
    [Range(1, int.MaxValue)] int Quantity
);
