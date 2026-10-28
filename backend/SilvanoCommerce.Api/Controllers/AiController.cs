
using Microsoft.AspNetCore.Mvc;
using SilvanoCommerce.Application.Ai;
using SilvanoCommerce.Application.Products;

namespace SilvanoCommerce.Api.Controllers
{
    [ApiController]
    [Route("api/ai")]
    public class AiController(AiSearchService aiSearchService, AiRecommendationService aiRecommendationService) : ControllerBase
    {
        [HttpPost("product-search")]
        public async Task<ActionResult<AiProductSearchResponseDto>> ProductSearch(AiProductSearchRequest request, CancellationToken cancellationToken)
        {
            try
            {
                var result = await aiSearchService.SearchAsync(request.Query, cancellationToken);
                return Ok(result);
            }
            catch (AiSearchUnavailableException)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable,
                    "AI search is temporarily unavailable. Try browsing or filtering products directly.");
            }
        }

        [HttpPost("recommendations")]
        public async Task<ActionResult<List<ProductDto>>> Recommendations(AiRecommendationRequest request, CancellationToken cancellationToken)
        {
            try
            {
                return Ok(await aiRecommendationService.RecommendAsync(request.ProductId, cancellationToken));
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }
            catch (AiRecommendationUnavailableException)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable,
                    "AI recommendations are temporarily unavailable.");
            }
        }
    }
}
