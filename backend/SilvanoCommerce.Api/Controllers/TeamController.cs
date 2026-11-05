using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SilvanoCommerce.Api.Auth;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Team;

namespace SilvanoCommerce.Api.Controllers
{
    [ApiController]
    [Route("api/team")]
    [Authorize(Policy = Policies.StoreOwner)]
    public class TeamController(TeamService teamService) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<List<TeamMemberDto>>> GetMembers(CancellationToken cancellationToken) =>
            Ok(await teamService.GetMembersAsync(cancellationToken));

        [HttpPost("invites")]
        public async Task<ActionResult<TeamMemberDto>> Invite(InviteStaffRequest request, CancellationToken cancellationToken)
        {
            try
            {
                return Ok(await teamService.InviteAsync(request, cancellationToken));
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (EmailUnavailableException)
            {
                return Problem("The invite was saved but the email could not be sent. Try sending it again.",
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }
        }

        [HttpDelete("{userId:guid}")]
        public async Task<IActionResult> Remove(Guid userId, CancellationToken cancellationToken)
        {
            try
            {
                await teamService.RemoveAsync(userId, cancellationToken);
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
    }
}
