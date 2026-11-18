using Microsoft.AspNetCore.Mvc;
using SilvanoCommerce.Application.Marketing;

namespace SilvanoCommerce.Api.Controllers
{
    public record UnsubscribeRequest(string? Token);

    /// <summary>
    /// Unsubscribing with the link in a marketing email, no sign-in needed: the token names the store and the customer.
    /// The storefront page asks first (a confirm button, so link scanners that open emails don't unsubscribe anyone),
    /// then posts here with X-Store. Mail apps' one-click unsubscribe (RFC 8058) posts to /one-click without a store
    /// header, so that path is exempt from store resolution and the token decides the store.
    /// </summary>
    [ApiController]
    [Route("api/unsubscribe")]
    public class UnsubscribeController(UnsubscribeService unsubscribe) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<UnsubscribeInfoDto>> Describe([FromQuery] string? token, CancellationToken cancellationToken)
        {
            var info = await unsubscribe.DescribeAsync(token, cancellationToken);
            return info is null ? NotFound() : Ok(info);
        }

        [HttpPost]
        public async Task<IActionResult> Unsubscribe(UnsubscribeRequest request, CancellationToken cancellationToken) =>
            await unsubscribe.UnsubscribeAsync(request.Token, cancellationToken) ? NoContent() : NotFound();

        /// <summary>RFC 8058: the mail app posts "List-Unsubscribe=One-Click"; the token in the address is what counts.</summary>
        [HttpPost("one-click")]
        public async Task<IActionResult> OneClick([FromQuery] string? token, CancellationToken cancellationToken) =>
            await unsubscribe.UnsubscribeAsync(token, cancellationToken) ? Ok() : NotFound();
    }
}
