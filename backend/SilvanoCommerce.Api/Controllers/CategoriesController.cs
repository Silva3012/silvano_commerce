using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SilvanoCommerce.Application.Categories;
using SilvanoCommerce.Api.Auth;

namespace SilvanoCommerce.Api.Controllers
{
    [ApiController]
    [Route("api/categories")]
    public class CategoriesController(CategoryService categoryService) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<List<CategoryDto>>> GetAllCategories([FromQuery] bool includeInactive, CancellationToken cancellationToken)
        {
            return Ok(await categoryService.GetAllCategoriesAsync(includeInactive && User.IsStoreAdmin(), cancellationToken));
        }

        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpPost]
        public async Task<ActionResult<CategoryDto>> CreateCategory(CreateCategoryRequest request, CancellationToken cancellationToken)
        {
            var category = await categoryService.CreateCategoryAsync(request, cancellationToken);
            return StatusCode(StatusCodes.Status201Created, category);
        }

        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpPut("{id:guid}")]
        public async Task<ActionResult<CategoryDto>> UpdateCategory(Guid id, UpdateCategoryRequest request, CancellationToken cancellationToken)
        {
            try
            {
                return Ok(await categoryService.UpdateCategoryAsync(id, request, cancellationToken));
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }
        }

        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> DeactivateCategory(Guid id, CancellationToken cancellationToken)
        {
            try
            {
                await categoryService.DeactivateCategoryAsync(id, cancellationToken);
                return NoContent();
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }
        }

        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpPost("{id:guid}/reactivate")]
        public async Task<IActionResult> ReactivateCategory(Guid id, CancellationToken cancellationToken)
        {
            try
            {
                await categoryService.ReactivateCategoryAsync(id, cancellationToken);
                return NoContent();
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }
        }
    }
}
