using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SilvanoCommerce.Api.Accounts;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Stores;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Api.Controllers
{
    /// <summary>Platform-level routes: they run without an X-Store header (see TenantResolutionMiddleware).</summary>
    [ApiController]
    [Route("api/stores")]
    public class StoresController(StoreService storeService, StoreSignupService signupService) : ControllerBase
    {
        /// <summary>Public lookup the storefront uses to check a store exists before rendering it.</summary>
        [HttpGet("{slug}")]
        public async Task<ActionResult<object>> GetStore(string slug, CancellationToken cancellationToken)
        {
            var store = await storeService.GetBySlugAsync(slug, cancellationToken);
            return store is null || store.Status != nameof(StoreStatus.Active)
                ? NotFound()
                : Ok(new { store.Slug, store.Name });
        }

        [HttpGet("slug-availability/{slug}")]
        public async Task<ActionResult<SlugAvailability>> CheckSlug(string slug, CancellationToken cancellationToken) =>
            Ok(await signupService.CheckSlugAsync(slug, cancellationToken));

        /// <summary>Creates a store awaiting email verification and emails its owner the link.</summary>
        [HttpPost]
        [EnableRateLimiting(RateLimits.EmailSending)]
        public async Task<ActionResult<StoreSignupResult>> SignUp(StoreSignupRequest request, CancellationToken cancellationToken)
        {
            try
            {
                return Accepted(await signupService.SignUpAsync(request, cancellationToken));
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (EmailUnavailableException ex)
            {
                return Problem(ex.Message, statusCode: StatusCodes.Status503ServiceUnavailable);
            }
        }

        /// <summary>
        /// Emails a new confirmation link if the store is still waiting for one and the email is its owner's. Always
        /// 202 otherwise too, so it can't be used to check which addresses own which stores.
        /// </summary>
        [HttpPost("resend-verification")]
        [EnableRateLimiting(RateLimits.EmailSending)]
        public async Task<IActionResult> ResendVerification(ResendStoreVerificationRequest request, CancellationToken cancellationToken)
        {
            try
            {
                await signupService.ResendVerificationAsync(request, cancellationToken);
                return Accepted();
            }
            catch (EmailUnavailableException ex)
            {
                return Problem(ex.Message, statusCode: StatusCodes.Status503ServiceUnavailable);
            }
        }

        public record VerifyStoreRequest([Required] string Token);

        /// <summary>Opens the store and returns a signed-in session for its owner.</summary>
        [HttpPost("verify")]
        public async Task<ActionResult<StoreVerified>> Verify(VerifyStoreRequest request, CancellationToken cancellationToken)
        {
            var verified = await signupService.VerifyAsync(request.Token, cancellationToken);
            return verified is null ? BadRequest("This link is invalid or has expired.") : Ok(verified);
        }
    }
}
