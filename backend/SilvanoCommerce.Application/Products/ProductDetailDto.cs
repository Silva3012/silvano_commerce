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
    List<ProductVariantDto> Variants,
    ProductDropDto? Drop = null
);

/// <summary>The drop a product is part of, as shown on its page.</summary>
public record ProductDropDto(Guid Id, string Name, DateTime? StartsAt, string? Location);
