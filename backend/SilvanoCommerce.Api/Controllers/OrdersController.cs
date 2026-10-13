
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using SilvanoCommerce.Application.Orders;

namespace SilvanoCommerce.Api.Controllers
{
    [ApiController]
    [Route("api/orders")]
    public class OrdersController(OrderService orderService) : ControllerBase
    {
        [HttpPost]
        public async Task<ActionResult<OrderDto>> CreateOrder(CreateOrderRequest request, CancellationToken cancellationToken)
        {
            try
            {
                var order = await orderService.CreateOrderAsync(request, cancellationToken);
                return Ok(order);
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}
