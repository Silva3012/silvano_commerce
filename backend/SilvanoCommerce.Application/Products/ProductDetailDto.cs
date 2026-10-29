namespace SilvanoCommerce.Application.Products;

public record ProductDetailDto(
    Guid Id,
    string Name,
    string? Description,
    decimal BasePrice,
    Guid CategoryId,
    string CategoryName,
    bool IsActive,
    string? ImageUrl,
    List<ProductVariantDto> Variants
);
