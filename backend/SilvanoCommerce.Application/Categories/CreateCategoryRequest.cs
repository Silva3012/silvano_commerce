using System.ComponentModel.DataAnnotations;

namespace SilvanoCommerce.Application.Categories;

public record CreateCategoryRequest(
    [Required, MaxLength(200)] string Name,
    string? Description
);
