namespace SilvanoCommerce.Application.Products;

public record ProductFilter(
    string? Category = null,
    string? Colour = null,
    string? Texture = null,
    decimal? MinLength = null,
    decimal? MaxLength = null,
    decimal? MaxPrice = null,
    bool IncludeInactive = false,
    string? Size = null,
    Guid? DropId = null
)
{
    public bool HasVariantFilters => Colour is not null || Texture is not null || Size is not null || MinLength is not null || MaxLength is not null;
}
