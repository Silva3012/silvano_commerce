using System.ComponentModel.DataAnnotations;

namespace SilvanoCommerce.Application.Products;

public record UpdateProductRequest(
    [Required, MaxLength(200)] string Name,
    string? Description,
    Guid CategoryId,
    [Range(0, double.MaxValue)] decimal BasePrice
);
