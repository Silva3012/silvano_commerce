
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
        public async Task<ActionResult<ProductDto>> GetProductById(Guid id, CancellationToken cancellationToken)
        {
            var product = await productService.GetProductByIdAsync(id, cancellationToken);
            return product is null ? NotFound() : Ok(product);
        }
    }
}