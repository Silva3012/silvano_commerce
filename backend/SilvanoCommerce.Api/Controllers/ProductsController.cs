
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using SilvanoCommerce.Application.Products;

namespace SilvanoCommerce.Api.Controllers
{
    [ApiController]
    [Route("api/products")]
    public class ProductsController(ProductService productService) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<List<ProductDto>>> GetAllProducts(CancellationToken cancellationToken)
        {
            return Ok(await productService.GetAllProductsAsync(cancellationToken));
        }

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ProductDetailDto>> GetProductById(Guid id, CancellationToken cancellationToken)
        {
            var product = await productService.GetProductByIdAsync(id, cancellationToken);
            return product is null ? NotFound() : Ok(product);
        }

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
    }
}