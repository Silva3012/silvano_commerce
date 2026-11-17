using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SilvanoCommerce.Api.Auth;
using SilvanoCommerce.Application.StorePolicies;

namespace SilvanoCommerce.Api.Controllers
{
    /// <summary>
    /// A store's privacy, returns and terms pages. Reading is public; publishing, editing and removing them is for the
    /// owner, who is responsible for what they say. <c>{kind}</c> is "privacy", "returns" or "terms"; anything else 404s.
    /// </summary>
    [ApiController]
    [Route("api/store-policies")]
    public class StorePoliciesController(StorePolicyService storePolicyService) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<List<StorePolicySummary>>> ListPolicies(CancellationToken cancellationToken) =>
            Ok(await storePolicyService.ListAsync(cancellationToken));

        [HttpGet("{kind}")]
        public async Task<ActionResult<StorePolicyDto>> GetPolicy(string kind, CancellationToken cancellationToken)
        {
            if (!StorePolicyKinds.TryParse(kind, out var policyKind)) return NotFound();
            var policy = await storePolicyService.GetAsync(policyKind, cancellationToken);
            return policy is null ? NotFound() : Ok(policy);
        }

        [Authorize(Policy = Policies.StoreOwner)]
        [HttpPut("{kind}")]
        public async Task<ActionResult<StorePolicyDto>> SavePolicy(string kind, SaveStorePolicyRequest request, CancellationToken cancellationToken)
        {
            if (!StorePolicyKinds.TryParse(kind, out var policyKind)) return NotFound();
            try
            {
                return Ok(await storePolicyService.SaveAsync(policyKind, request, cancellationToken));
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [Authorize(Policy = Policies.StoreOwner)]
        [HttpDelete("{kind}")]
        public async Task<IActionResult> DeletePolicy(string kind, CancellationToken cancellationToken)
        {
            if (!StorePolicyKinds.TryParse(kind, out var policyKind)) return NotFound();
            await storePolicyService.DeleteAsync(policyKind, cancellationToken);
            return NoContent();
        }

        /// <summary>A template filled in with the store's name and contact details, for the owner to edit before publishing.</summary>
        [Authorize(Policy = Policies.StoreOwner)]
        [HttpGet("{kind}/template")]
        public async Task<ActionResult<StorePolicyTemplate>> GetTemplate(string kind, CancellationToken cancellationToken)
        {
            if (!StorePolicyKinds.TryParse(kind, out var policyKind)) return NotFound();
            return Ok(await storePolicyService.GetTemplateAsync(policyKind, cancellationToken));
        }
    }
}
