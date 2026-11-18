using Microsoft.AspNetCore.Mvc;
using SilvanoCommerce.Application.Inventories;
using SilvanoCommerce.Api.Payments;
using SilvanoCommerce.Application.Payments;
using SilvanoCommerce.Infrastructure.Payments;

namespace SilvanoCommerce.Api.Controllers
{
    /// <summary>The storefront's side of paying: which gateway the store uses, and the order's payment state once the shopper is back.</summary>
    [ApiController]
    [Route("api/payments")]
    public class PaymentsController(PaymentSettingsService settings, PaymentService payments) : ControllerBase
    {
        /// <summary>The gateway shoppers pay through, or null when the store takes test orders without payment.</summary>
        [HttpGet("method")]
        public async Task<ActionResult<PaymentMethodDto>> GetMethod(CancellationToken cancellationToken) =>
            Ok(new PaymentMethodDto(await settings.GetProviderAsync(cancellationToken)));

        // Public like placing the order: the order id (a random GUID) is what the shopper holds. Only payment state comes back.
        [HttpGet("orders/{id:guid}")]
        public async Task<ActionResult<OrderPaymentDto>> GetOrderPayment(Guid id, CancellationToken cancellationToken)
        {
            var payment = await payments.GetOrderPaymentAsync(id, cancellationToken);
            return payment is null ? NotFound() : Ok(payment);
        }

        /// <summary>The shopper cancelled on the gateway: give the stock back now rather than when the order expires.</summary>
        [HttpPost("orders/{id:guid}/release")]
        public async Task<IActionResult> ReleaseUnpaidOrder(Guid id, CancellationToken cancellationToken)
        {
            if (await payments.GetOrderPaymentAsync(id, cancellationToken) is null)
            {
                return NotFound();
            }
            try
            {
                await payments.ReleaseUnpaidAsync(id, cancellationToken);
            }
            catch (StockConflictException ex)
            {
                // Only when its stock stayed busy through every retry; the unpaid-order job releases it later anyway.
                return Conflict(ex.Message);
            }
            return NoContent();
        }
    }

    public record PaymentMethodDto(string? Provider);

    /// <summary>
    /// Where gateways post payment confirmations (PayFast's ITN). Outside any store: the gateway sends no X-Store header,
    /// so the store comes from the order named in the notification (see TenantResolutionMiddleware and PaymentService).
    /// </summary>
    [ApiController]
    [Route("api/payment-notifications")]
    public class PaymentNotificationsController(PaymentService payments) : ControllerBase
    {
        [HttpPost("{provider}")]
        [Consumes("application/x-www-form-urlencoded")]
        [RawFormBody]
        public async Task<IActionResult> Notify(string provider, CancellationToken cancellationToken)
        {
            // Read raw, not via Request.Form: the signature covers the fields in the order PayFast sent them.
            using var reader = new StreamReader(Request.Body);
            var notification = PayFastGateway.ParseForm(await reader.ReadToEndAsync(cancellationToken));

            // 200 for anything handled, including rejections (logged): retrying a bad notification can't make it valid.
            // A failure to reach the database or PayFast's validate call throws (500), so PayFast retries later.
            await payments.HandleNotificationAsync(provider, notification, cancellationToken);
            return Ok();
        }
    }
}
