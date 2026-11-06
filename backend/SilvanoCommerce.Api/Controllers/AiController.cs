using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SilvanoCommerce.Application.Ai;
using SilvanoCommerce.Application.Products;
using SilvanoCommerce.Api.Auth;
using SilvanoCommerce.Api.RateLimiting;

namespace SilvanoCommerce.Api.Controllers
{
    [ApiController]
    [Route("api/ai")]
    public class AiController(
        AiSearchService aiSearchService,
        AiRecommendationService aiRecommendationService,
        AiAdminAssistantService aiAdminAssistantService) : ControllerBase
    {
        [HttpPost("product-search")]
        [AiRateLimit(AiEndpoint.ProductSearch)]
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
        [AiRateLimit(AiEndpoint.Recommendations)]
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

        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpPost("admin-assistant")]
        [AiRateLimit(AiEndpoint.AdminAssistant)]
        public async Task<ActionResult<AiAdminAssistantResponseDto>> AdminAssistant(AiAdminAssistantRequest request, CancellationToken cancellationToken)
        {
            try
            {
                return Ok(await aiAdminAssistantService.AskAsync(request.Question, cancellationToken));
            }
            catch (AiAdminAssistantUnavailableException)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable,
                    "AI admin assistant is temporarily unavailable.");
            }
        }
    }
}
