namespace SilvanoCommerce.Application.Ai;

/// <summary>A photo sent to the AI provider as it is: never stored.</summary>
public record AiImage(byte[] Data, string MediaType);

/// <summary>What the owner gives the listing assistant: notes, a photo, or both.</summary>
public record ProductDraftRequest(string? Notes, AiImage? Image);

/// <summary>A suggested variant, with a SKU the code made (unique in the store). Price and stock are set on save.</summary>
public record ProductDraftVariantDto(string Sku, string? Colour, string? Texture, string? Size, string? Length);

/// <summary>
/// A product draft for the owner to check and save through the normal endpoints. Nothing is saved by drafting.
/// <see cref="CategoryId"/> is always one of the store's categories (or null); <see cref="SuggestedCategoryName"/> is
/// a new category the owner might create; <see cref="Price"/> is only set when it was in the notes; <see cref="Warnings"/>
/// say what the checks changed.
/// </summary>
public record ProductDraftDto(
    string Name,
    string Description,
    Guid? CategoryId,
    string? SuggestedCategoryName,
    decimal? Price,
    List<ProductDraftVariantDto> Variants,
    List<string> Warnings);

public class AiProductDraftUnavailableException(string message) : Exception(message);
