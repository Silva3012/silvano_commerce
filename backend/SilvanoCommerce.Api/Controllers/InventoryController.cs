using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SilvanoCommerce.Application.Inventories;
using SilvanoCommerce.Api.Auth;

namespace SilvanoCommerce.Api.Controllers
{
    [ApiController]
    [Route("api/inventory")]
    [Authorize(Policy = Policies.StoreAdmin)]
    public class InventoryController(InventoryService inventoryService) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<List<InventoryDto>>> GetAllInventory([FromQuery] bool lowStockOnly, CancellationToken cancellationToken)
        {
            return Ok(await inventoryService.GetAllInventoryAsync(lowStockOnly, cancellationToken));
        }

        [HttpPut("{productVariantId:guid}")]
        public async Task<ActionResult<InventoryDto>> UpdateStock(Guid productVariantId, UpdateStockRequest request, CancellationToken cancellationToken)
        {
            try
            {
                return Ok(await inventoryService.UpdateStockAsync(productVariantId, request, cancellationToken));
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
    }
}
