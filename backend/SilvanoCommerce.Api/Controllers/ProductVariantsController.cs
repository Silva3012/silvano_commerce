using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SilvanoCommerce.Application.Products;
using SilvanoCommerce.Api.Auth;

namespace SilvanoCommerce.Api.Controllers
{
    [ApiController]
    [Route("api/products/{productId:guid}/variants")]
    [Authorize(Policy = Policies.StoreAdmin)]
    public class ProductVariantsController(ProductVariantService variantService) : ControllerBase
    {
        [HttpPost]
        public async Task<ActionResult<ProductVariantDto>> CreateVariant(Guid productId, CreateVariantRequest request, CancellationToken cancellationToken)
        {
            try
            {
                var variant = await variantService.CreateVariantAsync(productId, request, cancellationToken);
                return StatusCode(StatusCodes.Status201Created, variant);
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

        [HttpPut("{variantId:guid}")]
        public async Task<ActionResult<ProductVariantDto>> UpdateVariant(Guid productId, Guid variantId, UpdateVariantRequest request, CancellationToken cancellationToken)
        {
            try
            {
                return Ok(await variantService.UpdateVariantAsync(productId, variantId, request, cancellationToken));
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

        [HttpDelete("{variantId:guid}")]
        public async Task<IActionResult> DeactivateVariant(Guid productId, Guid variantId, CancellationToken cancellationToken)
        {
            try
            {
                await variantService.DeactivateVariantAsync(productId, variantId, cancellationToken);
                return NoContent();
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }
        }

        [HttpPost("{variantId:guid}/reactivate")]
        public async Task<IActionResult> ReactivateVariant(Guid productId, Guid variantId, CancellationToken cancellationToken)
        {
            try
            {
                await variantService.ReactivateVariantAsync(productId, variantId, cancellationToken);
                return NoContent();
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }
        }
    }
}
