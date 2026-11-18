using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SilvanoCommerce.Application.Products;
using SilvanoCommerce.Api.Auth;

namespace SilvanoCommerce.Api.Controllers
{
    [ApiController]
    [Route("api/products")]
    public class ProductsController(ProductService productService, ProductImageService productImageService) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<List<ProductDto>>> GetAllProducts(
            [FromQuery] string? category,
            [FromQuery] string? colour,
            [FromQuery] string? texture,
            [FromQuery] string? size,
            [FromQuery] decimal? minLength,
            [FromQuery] decimal? maxLength,
            [FromQuery] decimal? maxPrice,
            [FromQuery] bool includeInactive,
            [FromQuery] Guid? drop,
            CancellationToken cancellationToken)
        {
            var filter = new ProductFilter(
                category, colour, texture, minLength, maxLength, maxPrice,
                IncludeInactive: includeInactive && User.IsStoreAdmin(),
                Size: size,
                DropId: drop);
            return Ok(await productService.GetAllProductsAsync(filter, cancellationToken));
        }

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ProductDetailDto>> GetProductById(Guid id, [FromQuery] bool includeInactive, CancellationToken cancellationToken)
        {
            var product = await productService.GetProductByIdAsync(id, includeInactive && User.IsStoreAdmin(), cancellationToken);
            return product is null ? NotFound() : Ok(product);
        }

        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpPost]
        public async Task<ActionResult<ProductDto>> CreateProduct(CreateProductRequest request, CancellationToken cancellationToken)
        {
            try
            {
                var product = await productService.CreateProductAsync(request, cancellationToken);
                return CreatedAtAction(nameof(GetProductById), new { id = product.Id }, product);
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpPut("{id:guid}")]
        public async Task<ActionResult<ProductDto>> UpdateProduct(Guid id, UpdateProductRequest request, CancellationToken cancellationToken)
        {
            try
            {
                return Ok(await productService.UpdateProductAsync(id, request, cancellationToken));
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

        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> DeactivateProduct(Guid id, CancellationToken cancellationToken)
        {
            try
            {
                await productService.DeactivateProductAsync(id, cancellationToken);
                return NoContent();
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }
        }

        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpPost("{id:guid}/reactivate")]
        public async Task<IActionResult> ReactivateProduct(Guid id, CancellationToken cancellationToken)
        {
            try
            {
                await productService.ReactivateProductAsync(id, cancellationToken);
                return NoContent();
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

        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpPost("{id:guid}/image")]
        [RequestSizeLimit(5_000_000)]
        public async Task<ActionResult<ProductDto>> UploadProductImage(Guid id, IFormFile file, CancellationToken cancellationToken)
        {
            if (file.Length == 0)
            {
                return BadRequest("No image file was provided.");
            }

            try
            {
                await using var stream = file.OpenReadStream();
                var product = await productImageService.UploadProductImageAsync(id, stream, file.ContentType, file.FileName, cancellationToken);
                return Ok(product);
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

        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpDelete("{id:guid}/image")]
        public async Task<IActionResult> DeleteProductImage(Guid id, CancellationToken cancellationToken)
        {
            try
            {
                await productImageService.RemoveProductImageAsync(id, cancellationToken);
                return NoContent();
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }
        }
    }
}