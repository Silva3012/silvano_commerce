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
        AiAdminAssistantService aiAdminAssistantService,
        ProductDraftService productDraftService) : ControllerBase
    {
        /// <summary>
        /// The listing assistant: notes and/or one photo (multipart) in, a product draft out. Nothing is saved, and the
        /// photo is only passed to the AI; the owner saves the product (and uploads the photo) through the usual endpoints.
        /// </summary>
        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpPost("product-draft")]
        [AiRateLimit(AiEndpoint.ProductDraft)]
        [RequestSizeLimit(3_000_000)]
        public async Task<ActionResult<ProductDraftDto>> ProductDraft([FromForm] string? notes, IFormFile? image, CancellationToken cancellationToken)
        {
            AiImage? photo = null;
            if (image is not null)
            {
                if (image.Length > ProductDraftService.MaxImageBytes)
                {
                    return BadRequest("The photo must be under 2 MB.");
                }
                using var buffer = new MemoryStream();
                await image.CopyToAsync(buffer, cancellationToken);
                photo = new AiImage(buffer.ToArray(), image.ContentType);
            }
            try
            {
                return Ok(await productDraftService.DraftAsync(new ProductDraftRequest(notes, photo), cancellationToken));
            }
            catch (System.ComponentModel.DataAnnotations.ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (AiProductDraftUnavailableException)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable,
                    "The listing assistant is temporarily unavailable. Fill the form in yourself, or try again shortly.");
            }
        }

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
