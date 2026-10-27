namespace SilvanoCommerce.Application.Inventories;

public record InventoryDto(
    Guid ProductVariantId,
    Guid ProductId,
    string ProductName,
    string Sku,
    string VariantLabel,
    int Quantity,
    DateTime UpdatedAt
);
