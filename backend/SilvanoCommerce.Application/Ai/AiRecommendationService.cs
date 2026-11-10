using System.Text.Json;
using SilvanoCommerce.Application.Ai.Prompts;
using SilvanoCommerce.Application.Products;
using SilvanoCommerce.Application.Settings;

namespace SilvanoCommerce.Application.Ai
{
    public class AiRecommendationService(
        IAiProvider aiProvider,
        ProductService productService,
        StoreSettingsService storeSettingsService,
        IRecommendationCache? cache = null)
    {
        private const int MaxRecommendations = 3;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
        };

        public async Task<List<ProductDto>> RecommendAsync(Guid productId, CancellationToken cancellationToken = default)
        {
            var source = await productService.GetProductByIdAsync(productId, cancellationToken: cancellationToken)
                ?? throw new KeyNotFoundException($"Product '{productId}' was not found.");

            var candidates = await productService.GetCandidateProductsAsync(productId, cancellationToken);
            if (candidates.Count == 0)
            {
                return [];
            }
            var candidatesById = candidates.ToDictionary(c => c.Id);

            if (cache is not null && cache.TryGet(productId, out var cachedIds))
            {
                return ToProducts(cachedIds, candidatesById);
            }

            var userMessage = JsonSerializer.Serialize(new
            {
                viewedProduct = ToSummary(source),
                candidates = candidates.Select(ToSummary),
            });

            var settings = await storeSettingsService.GetAsync(cancellationToken);

            string rawOutput;
            try
            {
                rawOutput = await aiProvider.GenerateStructuredOutputAsync(
                    RecommendationPrompt.Build(settings.BusinessDescription),
                    userMessage,
                    RecommendationPrompt.JsonSchema,
                    cancellationToken);
            }
            catch (Exception ex) when (ex is not AiRecommendationUnavailableException)
            {
                throw new AiRecommendationUnavailableException("AI recommendations are temporarily unavailable.");
            }

            AiRecommendationResult? result;
            try
            {
                result = JsonSerializer.Deserialize<AiRecommendationResult>(rawOutput, JsonOptions);
            }
            catch (JsonException)
            {
                throw new AiRecommendationUnavailableException("AI recommendations returned an unexpected response.");
            }

            if (result is null)
            {
                throw new AiRecommendationUnavailableException("AI recommendations returned an unexpected response.");
            }

            // Only ids that are real candidates survive: the AI can't introduce a product that doesn't exist.
            var recommendedIds = result.ProductIds
                .Where(id => Guid.TryParse(id, out _))
                .Select(id => Guid.Parse(id))
                .Distinct()
                .Where(candidatesById.ContainsKey)
                .Take(MaxRecommendations)
                .ToList();
            cache?.Set(productId, recommendedIds);

            return ToProducts(recommendedIds, candidatesById);
        }

        /// <summary>
        /// Current data for each id that's still a candidate (still active, in an active category). A cached
        /// id for a product deactivated since is simply dropped.
        /// </summary>
        private static List<ProductDto> ToProducts(IEnumerable<Guid> ids, Dictionary<Guid, ProductDetailDto> candidatesById) =>
            ids
                .Where(candidatesById.ContainsKey)
                .Select(id =>
                {
                    var c = candidatesById[id];
                    var isAvailable = c.Variants.Any(v => v.StockQuantity > 0);
                    return new ProductDto(c.Id, c.Name, c.Description, c.BasePrice, c.CategoryId, c.CategoryName, c.IsActive, c.ImageUrl, isAvailable);
                })
                .ToList();

        private static ProductSummary ToSummary(ProductDetailDto product) => new(
            product.Id,
            product.Name,
            product.CategoryName,
            product.BasePrice,
            product.Variants.Select(v => new VariantSummary(v.Size, v.Length, v.Colour, v.Texture)).ToList());

        private record ProductSummary(Guid Id, string Name, string CategoryName, decimal BasePrice, List<VariantSummary> Variants);

        private record VariantSummary(string? Size, string? Length, string? Colour, string? Texture);

        private record AiRecommendationResult(List<string> ProductIds);
    }
}
