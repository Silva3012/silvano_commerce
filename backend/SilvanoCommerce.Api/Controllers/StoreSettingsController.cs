using SilvanoCommerce.Api.Auth;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SilvanoCommerce.Application.Settings;

namespace SilvanoCommerce.Api.Controllers
{
    [ApiController]
    [Route("api/store-settings")]
    public class StoreSettingsController(StoreSettingsService storeSettingsService) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<StoreSettingsDto>> GetStoreSettings(CancellationToken cancellationToken)
        {
            return Ok(await storeSettingsService.GetAsync(cancellationToken));
        }

        [Authorize(Policy = Policies.StoreOwner)]
        [HttpPut]
        public async Task<ActionResult<StoreSettingsDto>> UpdateStoreSettings(UpdateStoreSettingsRequest request, CancellationToken cancellationToken)
        {
            try
            {
                return Ok(await storeSettingsService.UpdateAsync(request, cancellationToken));
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        /// <summary>
        /// Contact details and social links for the storefront footer, replaced as a whole. Separate from the text
        /// settings so callers that only send those (the text form, the demo store script) never clear them.
        /// </summary>
        [Authorize(Policy = Policies.StoreOwner)]
        [HttpPut("contact")]
        public async Task<ActionResult<StoreSettingsDto>> UpdateContact(StoreContactDetails request, CancellationToken cancellationToken)
        {
            try
            {
                return Ok(await storeSettingsService.UpdateContactAsync(request, cancellationToken));
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        /// <summary>
        /// Collection and delivery: which ways the store offers (at least one) and what checkout says about each, replaced
        /// as a whole. Separate, like contact details, so the other settings forms never reset it.
        /// </summary>
        [Authorize(Policy = Policies.StoreOwner)]
        [HttpPut("fulfilment")]
        public async Task<ActionResult<StoreSettingsDto>> UpdateFulfilment(StoreFulfilmentSettings request, CancellationToken cancellationToken)
        {
            try
            {
                return Ok(await storeSettingsService.UpdateFulfilmentAsync(request, cancellationToken));
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        /// <summary>The homepage layout (sections in order, spotlight product). Separate from the text settings above.</summary>
        [Authorize(Policy = Policies.StoreOwner)]
        [HttpPut("homepage")]
        public async Task<ActionResult<StoreSettingsDto>> UpdateHomepage(UpdateHomepageRequest request, CancellationToken cancellationToken)
        {
            try
            {
                return Ok(await storeSettingsService.UpdateHomepageAsync(request, cancellationToken));
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}
