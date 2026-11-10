using System.Text.Json;
using SilvanoCommerce.Application.Ai.Prompts;
using SilvanoCommerce.Application.Products;
using SilvanoCommerce.Application.Settings;

namespace SilvanoCommerce.Application.Ai
{
    public class AiSearchService(IAiProvider aiProvider, ProductService productService, StoreSettingsService storeSettingsService)
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
        };

        public async Task<AiProductSearchResponseDto> SearchAsync(string query, CancellationToken cancellationToken = default)
        {
            var settings = await storeSettingsService.GetAsync(cancellationToken);

            string rawOutput;
            try
            {
                rawOutput = await aiProvider.GenerateStructuredOutputAsync(
                    ProductSearchPrompt.Build(settings.BusinessDescription),
                    query,
                    ProductSearchPrompt.JsonSchema,
                    cancellationToken);
            }
            catch (Exception ex) when (ex is not AiSearchUnavailableException)
            {
                throw new AiSearchUnavailableException("AI search is temporarily unavailable.");
            }

            AiSearchCriteria? criteria;
            try
            {
                criteria = JsonSerializer.Deserialize<AiSearchCriteria>(rawOutput, JsonOptions);
            }
            catch (JsonException)
            {
                throw new AiSearchUnavailableException("AI search returned an unexpected response.");
            }

            if (criteria is null)
            {
                throw new AiSearchUnavailableException("AI search returned an unexpected response.");
            }

            ValidateCriteria(criteria);

            var filter = new ProductFilter(
                Category: criteria.Category,
                Colour: criteria.Colour,
                Texture: criteria.Texture,
                MinLength: criteria.MinLength,
                MaxLength: criteria.MaxLength,
                MaxPrice: criteria.MaxPrice,
                Size: criteria.Size);

            var products = await productService.GetAllProductsAsync(filter, cancellationToken);

            var criteriaDto = new AiSearchCriteriaDto(
                criteria.Category,
                criteria.Colour,
                criteria.Texture,
                criteria.MinLength,
                criteria.MaxLength,
                criteria.MaxPrice,
                criteria.Size);

            return new AiProductSearchResponseDto(products, criteriaDto);
        }

        private static void ValidateCriteria(AiSearchCriteria criteria)
        {
            if (criteria.MinLength is < 0 || criteria.MaxLength is < 0 || criteria.MaxPrice is < 0)
            {
                throw new AiSearchUnavailableException("AI search returned invalid criteria.");
            }

            if (criteria.MinLength is not null && criteria.MaxLength is not null && criteria.MinLength > criteria.MaxLength)
            {
                throw new AiSearchUnavailableException("AI search returned invalid criteria.");
            }
        }
    }
}
