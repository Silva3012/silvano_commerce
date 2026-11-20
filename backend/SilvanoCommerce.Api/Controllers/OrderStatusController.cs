using Microsoft.AspNetCore.Mvc;
using SilvanoCommerce.Application.Orders;

namespace SilvanoCommerce.Api.Controllers
{
    /// <summary>
    /// The shopper's order status page, opened from an order email or their account: public, no sign-in. The key names
    /// the order and must belong to the store in X-Store; anything else is a plain 404.
    /// </summary>
    [ApiController]
    [Route("api/order-status")]
    public class OrderStatusController(OrderTrackingService tracking) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<ShopperOrderDto>> Get([FromQuery] string? key, CancellationToken cancellationToken)
        {
            var order = await tracking.GetForShopperAsync(key, cancellationToken);
            return order is null ? NotFound() : Ok(order);
        }
    }
}
