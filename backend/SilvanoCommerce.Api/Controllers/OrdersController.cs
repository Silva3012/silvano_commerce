using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SilvanoCommerce.Application.Inventories;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Application.Payments;
using SilvanoCommerce.Api.Auth;

namespace SilvanoCommerce.Api.Controllers
{
    [ApiController]
    [Route("api/orders")]
    public class OrdersController(OrderService orderService, OrderTrackingService tracking) : ControllerBase
    {
        [HttpPost]
        public async Task<ActionResult<OrderDto>> CreateOrder(CreateOrderRequest request, CancellationToken cancellationToken)
        {
            try
            {
                var order = await orderService.CreateOrderAsync(request, cancellationToken);
                return Ok(order);
            }
            catch (StockConflictException ex)
            {
                return Conflict(ex.Message);
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (PaymentUnavailableException ex)
            {
                // The gateway couldn't start the payment; the order was released, so the shopper can simply try again.
                return StatusCode(StatusCodes.Status503ServiceUnavailable, ex.Message);
            }
        }

        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpGet]
        public async Task<ActionResult<List<OrderDto>>> GetAllOrders(CancellationToken cancellationToken)
        {
            return Ok(await orderService.GetAllOrdersAsync(cancellationToken));
        }

        /// <summary>Sales at a glance, including orders and revenue per channel (the admin orders page and the AI assistant).</summary>
        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpGet("sales-summary")]
        public async Task<ActionResult<SalesSummaryDto>> GetSalesSummary(CancellationToken cancellationToken) =>
            Ok(await orderService.GetSalesSummaryAsync(cancellationToken));

        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpGet("{id:guid}")]
        public async Task<ActionResult<OrderDto>> GetOrderById(Guid id, CancellationToken cancellationToken)
        {
            var order = await orderService.GetOrderByIdAsync(id, cancellationToken);
            return order is null ? NotFound() : Ok(order);
        }

        [Authorize(Policy = Policies.StoreAdmin)]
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
            catch (StockConflictException ex)
            {
                return Conflict(ex.Message);
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
        }
    
        /// <summary>Moves the order on (ready for collection, shipped with optional tracking, delivered); see FulfilmentStatusRules.</summary>
        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpPut("{id:guid}/fulfilment")]
        public async Task<ActionResult<OrderDto>> UpdateFulfilment(Guid id, UpdateFulfilmentRequest request, CancellationToken cancellationToken)
        {
            try
            {
                return Ok(await tracking.UpdateFulfilmentAsync(id, request, cancellationToken));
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
