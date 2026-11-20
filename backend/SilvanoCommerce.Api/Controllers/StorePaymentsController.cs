using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SilvanoCommerce.Api.Auth;
using SilvanoCommerce.Application.Payments;

namespace SilvanoCommerce.Api.Controllers
{
    /// <summary>The store's own payment gateway account. Owner-only: whoever controls this controls where money goes.</summary>
    [ApiController]
    [Route("api/store-payments")]
    [Authorize(Policy = Policies.StoreOwner)]
    public class StorePaymentsController(PaymentSettingsService settings) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<PaymentSettingsDto>> Get(CancellationToken cancellationToken) =>
            Ok(await settings.GetAsync(cancellationToken));

        [HttpPut("payfast")]
        public async Task<ActionResult<PaymentSettingsDto>> SavePayFast(SavePayFastSettingsRequest request, CancellationToken cancellationToken)
        {
            try
            {
                return Ok(await settings.SavePayFastAsync(request, cancellationToken));
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpDelete]
        public async Task<IActionResult> Disconnect(CancellationToken cancellationToken)
        {
            await settings.DisconnectAsync(cancellationToken);
            return NoContent();
        }
    }
}
