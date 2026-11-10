namespace SilvanoCommerce.Application.Products;

public record ProductVariantDto(
    Guid Id,
    string Sku,
    string? Length,
    string? Colour,
    string? Texture,
    string? Size,
    decimal Price,
    bool IsActive,
    int StockQuantity
);
