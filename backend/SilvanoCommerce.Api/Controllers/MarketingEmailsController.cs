using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SilvanoCommerce.Api.Auth;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Marketing;

namespace SilvanoCommerce.Api.Controllers
{
    /// <summary>
    /// The owner's marketing emails to customers who agreed to news and offers (ADR-018): who an email would reach, a test
    /// copy to the owner, sending, and how far each email has got. Owner only, like the marketing list download.
    /// </summary>
    [ApiController]
    [Route("api/marketing-emails")]
    [Authorize(Policy = Policies.StoreOwner)]
    public class MarketingEmailsController(MarketingEmailService marketing) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<List<MarketingEmailDto>>> List(CancellationToken cancellationToken) =>
            Ok(await marketing.ListAsync(cancellationToken));

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<MarketingEmailDto>> Get(Guid id, CancellationToken cancellationToken)
        {
            var email = await marketing.GetAsync(id, cancellationToken);
            return email is null ? NotFound() : Ok(email);
        }

        /// <summary>How many people an audience reaches now, and how many more the store can email today.</summary>
        [HttpGet("audience")]
        public async Task<ActionResult<MarketingAudienceDto>> Audience(
            [FromQuery] string? audience, [FromQuery] Guid? dropId, CancellationToken cancellationToken)
        {
            try
            {
                return Ok(await marketing.CountAudienceAsync(audience, dropId, cancellationToken));
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        /// <summary>Sends one copy to the signed-in owner now. Nothing is recorded.</summary>
        [HttpPost("test")]
        public async Task<IActionResult> SendTest(SendMarketingEmailRequest request, CancellationToken cancellationToken)
        {
            var ownerEmail = User.FindFirstValue(ClaimTypes.Email);
            if (string.IsNullOrEmpty(ownerEmail)) return Forbid();
            try
            {
                await marketing.SendTestAsync(request, ownerEmail, cancellationToken);
                return NoContent();
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (EmailUnavailableException)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, "The test email couldn't be sent just now. Please try again.");
            }
        }

        /// <summary>Queues the email for everyone in the audience who agrees to marketing now; it goes out gradually.</summary>
        [HttpPost]
        public async Task<ActionResult<MarketingEmailDto>> Send(SendMarketingEmailRequest request, CancellationToken cancellationToken)
        {
            try
            {
                return StatusCode(StatusCodes.Status201Created, await marketing.QueueAsync(request, User.UserId(), cancellationToken));
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}
