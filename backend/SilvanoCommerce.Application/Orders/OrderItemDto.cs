namespace SilvanoCommerce.Application.Orders;

public record OrderItemDto(
    Guid Id,
    Guid ProductVariantId,
    Guid ProductId,
    string ProductName,
    string SelectedVariation,
    int Quantity,
    decimal UnitPrice,
    decimal Subtotal
);
