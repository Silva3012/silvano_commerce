using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SilvanoCommerce.Api.Auth;
using SilvanoCommerce.Application.Videos;

namespace SilvanoCommerce.Api.Controllers
{
    /// <summary>The YouTube videos on a store's storefront. Reading is public; changes need a store admin (Owner or Staff).</summary>
    [ApiController]
    [Route("api/store-videos")]
    public class StoreVideosController(StoreVideoService storeVideoService) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<List<StoreVideoDto>>> GetVideos([FromQuery] bool includeInactive, CancellationToken cancellationToken)
        {
            return Ok(await storeVideoService.GetVideosAsync(includeInactive && User.IsStoreAdmin(), cancellationToken));
        }

        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpPost]
        public async Task<ActionResult<StoreVideoDto>> CreateVideo(SaveStoreVideoRequest request, CancellationToken cancellationToken)
        {
            try
            {
                return StatusCode(StatusCodes.Status201Created, await storeVideoService.CreateAsync(request, cancellationToken));
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpPut("{id:guid}")]
        public async Task<ActionResult<StoreVideoDto>> UpdateVideo(Guid id, SaveStoreVideoRequest request, CancellationToken cancellationToken)
        {
            try
            {
                return Ok(await storeVideoService.UpdateAsync(id, request, cancellationToken));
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
        [HttpPut("order")]
        public async Task<ActionResult<List<StoreVideoDto>>> ReorderVideos(ReorderStoreVideosRequest request, CancellationToken cancellationToken)
        {
            try
            {
                return Ok(await storeVideoService.ReorderAsync(request, cancellationToken));
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpPost("{id:guid}/deactivate")]
        public Task<IActionResult> DeactivateVideo(Guid id, CancellationToken cancellationToken) =>
            NoContentOrNotFound(() => storeVideoService.DeactivateAsync(id, cancellationToken));

        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpPost("{id:guid}/reactivate")]
        public Task<IActionResult> ReactivateVideo(Guid id, CancellationToken cancellationToken) =>
            NoContentOrNotFound(() => storeVideoService.ReactivateAsync(id, cancellationToken));

        /// <summary>Deletes the video for good (nothing refers to videos, unlike products, where DELETE only deactivates).</summary>
        [Authorize(Policy = Policies.StoreAdmin)]
        [HttpDelete("{id:guid}")]
        public Task<IActionResult> DeleteVideo(Guid id, CancellationToken cancellationToken) =>
            NoContentOrNotFound(() => storeVideoService.DeleteAsync(id, cancellationToken));

        private async Task<IActionResult> NoContentOrNotFound(Func<Task> action)
        {
            try
            {
                await action();
                return NoContent();
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }
        }
    }
}
