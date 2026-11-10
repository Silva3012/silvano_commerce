namespace SilvanoCommerce.Application.Ai;

public record AiSearchCriteriaDto(
    string? Category,
    string? Colour,
    string? Texture,
    decimal? MinLength,
    decimal? MaxLength,
    decimal? MaxPrice,
    string? Size = null
);
