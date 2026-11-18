using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SilvanoCommerce.Api.Auth;
using SilvanoCommerce.Application.Drops;

namespace SilvanoCommerce.Api.Controllers
{
    /// <summary>
    /// The store's drops (an event, a launch, a collection). The list of drops with something on sale and each drop's
    /// visible products are public, for the storefront; the full list, changes and buyers are for store admins, and the
    /// marketing list download for the owner.
    /// </summary>
    [ApiController]
    [Route("api/drops")]
    public class DropsController(DropService dropService) : ControllerBase
    {
        /// <summary>Drops with something on sale, for shoppers; every drop for store admins asking with includeInactive.</summary>
        [HttpGet]
        public async Task<ActionResult<List<DropDto>>> ListDrops([FromQuery] bool includeInactive, CancellationToken cancellationToken) =>
            Ok(includeInactive && User.IsStoreAdmin()
                ? await dropService.ListAsync(cancellationToken)
                : await dropService.ListVisibleAsync(cancellationToken));

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<DropDetailDto>> GetDrop(Guid id, [FromQuery] bool includeInactive, CancellationToken cancellationToken)
        {
            var drop = await dropService.GetAsync(id, includeInactive && User.IsStoreAdmin(), cancellationToken);
            return drop is null ? NotFound() : Ok(drop);
        }

        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpPost]
        public async Task<ActionResult<DropDto>> CreateDrop(SaveDropRequest request, CancellationToken cancellationToken)
        {
            try
            {
                return StatusCode(StatusCodes.Status201Created, await dropService.CreateAsync(request, cancellationToken));
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpPut("{id:guid}")]
        public async Task<ActionResult<DropDto>> UpdateDrop(Guid id, SaveDropRequest request, CancellationToken cancellationToken)
        {
            try
            {
                return Ok(await dropService.UpdateAsync(id, request, cancellationToken));
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }
        }

        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpPut("{id:guid}/products")]
        public async Task<IActionResult> SetDropProducts(Guid id, SetDropProductsRequest request, CancellationToken cancellationToken)
        {
            try
            {
                await dropService.SetProductsAsync(id, request, cancellationToken);
                return NoContent();
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }
        }

        /// <summary>Deletes the drop; its products and orders stay, no longer grouped.</summary>
        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> DeleteDrop(Guid id, CancellationToken cancellationToken)
        {
            try
            {
                await dropService.DeleteAsync(id, cancellationToken);
                return NoContent();
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }
        }

        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpGet("{id:guid}/buyers")]
        public async Task<ActionResult<List<DropBuyerDto>>> GetBuyers(Guid id, CancellationToken cancellationToken)
        {
            try
            {
                return Ok(await dropService.GetBuyersAsync(id, cancellationToken));
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }
        }

        /// <summary>The drop's buyers who agreed to marketing, as a CSV file.</summary>
        [Authorize(Policy = Policies.StoreOwner)]
        [HttpGet("{id:guid}/buyers/marketing-list")]
        public async Task<IActionResult> MarketingList(Guid id, CancellationToken cancellationToken)
        {
            try
            {
                var csv = await dropService.ExportMarketingListAsync(id, cancellationToken);
                // With a byte order mark so Excel reads names with accents correctly.
                var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray();
                return File(bytes, "text/csv; charset=utf-8", "marketing-list.csv");
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }
        }
    }
}
