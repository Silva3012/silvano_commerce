using SilvanoCommerce.Application.Products;

namespace SilvanoCommerce.Application.Ai;

public record AiProductSearchResponseDto(
    List<ProductDto> Products,
    AiSearchCriteriaDto InterpretedCriteria
);
