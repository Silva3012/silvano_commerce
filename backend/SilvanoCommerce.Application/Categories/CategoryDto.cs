namespace SilvanoCommerce.Application.Categories;

public record CategoryDto(
    Guid Id,
    string Name,
    string? Description,
    bool IsActive
);
