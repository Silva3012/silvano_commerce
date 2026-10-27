
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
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

        [Authorize(Policy = "Admin")]
        [HttpGet]
        public async Task<ActionResult<List<OrderDto>>> GetAllOrders(CancellationToken cancellationToken)
        {
            return Ok(await orderService.GetAllOrdersAsync(cancellationToken));
        }

        [Authorize(Policy = "Admin")]
        [HttpGet("{id:guid}")]
        public async Task<ActionResult<OrderDto>> GetOrderById(Guid id, CancellationToken cancellationToken)
        {
            var order = await orderService.GetOrderByIdAsync(id, cancellationToken);
            return order is null ? NotFound() : Ok(order);
        }

        [Authorize(Policy = "Admin")]
        [HttpPut("{id:guid}/status")]
        public async Task<ActionResult<OrderDto>> UpdateOrderStatus(Guid id, UpdateOrderStatusRequest request, CancellationToken cancellationToken)
        {
            try
            {
                return Ok(await orderService.UpdateOrderStatusAsync(id, request.Status, cancellationToken));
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
    }
}
