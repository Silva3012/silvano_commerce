using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SilvanoCommerce.Api.Auth;
using SilvanoCommerce.Application.Payments;

namespace SilvanoCommerce.Api.Controllers
{
    /// <summary>The store's own payment gateway accounts. Owner-only: whoever controls this controls where money goes.</summary>
    [ApiController]
    [Route("api/store-payments")]
    [Authorize(Policy = Policies.StoreOwner)]
    public class StorePaymentsController(PaymentConnectionService connections) : ControllerBase
    {
        /// <summary>The connected gateways (secrets never returned) and every gateway the store can connect, with its fields.</summary>
        [HttpGet]
        public async Task<ActionResult<PaymentSettingsDto>> Get(CancellationToken cancellationToken) =>
            Ok(await connections.GetAsync(cancellationToken));

        /// <summary>
        /// Connects or reconnects one gateway. The body is the gateway's fields as a flat object, e.g. PayFast's
        /// <c>{ "merchantId", "merchantKey", "passphrase" }</c> or Yoco's <c>{ "secretKey" }</c>.
        /// </summary>
        [HttpPut("{provider}")]
        public async Task<ActionResult<PaymentSettingsDto>> Connect(
            string provider, Dictionary<string, string?> values, CancellationToken cancellationToken)
        {
            try
            {
                return Ok(await connections.ConnectAsync(provider, values, cancellationToken));
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpDelete("{provider}")]
        public async Task<IActionResult> Disconnect(string provider, CancellationToken cancellationToken)
        {
            await connections.DisconnectAsync(provider, cancellationToken);
            return NoContent();
        }
    }
}
