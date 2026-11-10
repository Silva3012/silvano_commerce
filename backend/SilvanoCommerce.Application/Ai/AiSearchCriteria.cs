namespace SilvanoCommerce.Application.Ai;

/// <summary>
/// The structured criteria extracted from a customer's free-text search query.
/// Deserialized from the LLM's JSON output - every field is optional since the
/// query may not mention a given attribute at all.
/// </summary>
public record AiSearchCriteria(
    string? Category,
    string? Colour,
    string? Texture,
    decimal? MinLength,
    decimal? MaxLength,
    decimal? MaxPrice,
    string? Size = null
);
