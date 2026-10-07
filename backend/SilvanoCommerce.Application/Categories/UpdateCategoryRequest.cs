using System.ComponentModel.DataAnnotations;

namespace SilvanoCommerce.Application.Categories;

public record UpdateCategoryRequest(
    [Required, MaxLength(200)] string Name,
    string? Description
);
