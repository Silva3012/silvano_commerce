using Microsoft.AspNetCore.Mvc;
using SilvanoCommerce.Application.Stores;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Api.Controllers
{
    [ApiController]
    [Route("api/stores")]
    public class StoresController(StoreService storeService) : ControllerBase
    {
        /// <summary>Public lookup the storefront uses to check a store exists before rendering it.</summary>
        [HttpGet("{slug}")]
        public async Task<ActionResult<object>> GetStore(string slug, CancellationToken cancellationToken)
        {
            var store = await storeService.GetBySlugAsync(slug, cancellationToken);
            return store is null || store.Status != nameof(StoreStatus.Active)
                ? NotFound()
                : Ok(new { store.Slug, store.Name });
        }
    }
}
