using System.ComponentModel.DataAnnotations;

namespace SilvanoCommerce.Application.Products;

public record UpdateVariantRequest(
    [Required, MaxLength(50)] string Sku,
    [MaxLength(50)] string? Length,
    [MaxLength(50)] string? Colour,
    [MaxLength(50)] string? Texture,
    [Range(0, double.MaxValue)] decimal Price,
    [MaxLength(50)] string? Size = null
);
