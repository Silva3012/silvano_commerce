namespace SilvanoCommerce.Application.Products;

public record ProductDto(
    Guid Id,
    string Name,
    string? Description,
    decimal BasePrice,
    Guid CategoryId,
    string CategoryName,
    bool IsActive,
    bool IsAvailable
);