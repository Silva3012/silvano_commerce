using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SilvanoCommerce.Api.Accounts;
using SilvanoCommerce.Api.Auth;
using SilvanoCommerce.Application.Accounts;
using SilvanoCommerce.Application.Auth;

namespace SilvanoCommerce.Api.Controllers
{
    [ApiController]
    [Route("api/auth")]
    public class AuthController(AuthService authService, AccountService accountService) : ControllerBase
    {
        [HttpPost("login")]
        public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
        {
            var response = await authService.LoginAsync(request, cancellationToken);
            return response is null ? Unauthorized("Invalid email or password.") : Ok(response);
        }

        /// <summary>Lets the frontend verify a stored token is still valid and the user still works in this store.</summary>
        [HttpGet("me")]
        [Authorize(Policy = Policies.StoreAdmin)]
        public ActionResult<object> Me() =>
            Ok(new { email = User.FindFirstValue(ClaimTypes.Email), role = User.FindFirstValue(ClaimTypes.Role) });

        public record ForgotPasswordRequest([Required, MaxLength(320)] string Email);

        /// <summary>Always 202, whether or not the address has an account.</summary>
        [HttpPost("forgot-password")]
        [EnableRateLimiting(RateLimits.EmailSending)]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken cancellationToken)
        {
            await accountService.RequestPasswordResetAsync(request.Email, cancellationToken);
            return Accepted();
        }

        public record SetPasswordRequest([Required] string Token, [Required] string Password);

        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword(SetPasswordRequest request, CancellationToken cancellationToken)
        {
            try
            {
                return await accountService.ResetPasswordAsync(request.Token, request.Password, cancellationToken)
                    ? NoContent()
                    : BadRequest("This link is invalid or has expired.");
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        /// <summary>Sets an invited staff member's password and signs them in.</summary>
        [HttpPost("accept-invite")]
        public async Task<ActionResult<LoginResponse>> AcceptInvite(SetPasswordRequest request, CancellationToken cancellationToken)
        {
            try
            {
                var login = await accountService.AcceptInviteAsync(request.Token, request.Password, cancellationToken);
                return login is null ? BadRequest("This link is invalid or has expired.") : Ok(login);
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}
