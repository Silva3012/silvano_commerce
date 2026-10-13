using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SilvanoCommerce.Application.Auth;

namespace SilvanoCommerce.Api.Controllers
{
    [ApiController]
    [Route("api/auth")]
    public class AuthController(AuthService authService) : ControllerBase
    {
        [HttpPost("login")]
        public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
        {
            var response = await authService.LoginAsync(request, cancellationToken);
            return response is null ? Unauthorized("Invalid email or password.") : Ok(response);
        }

        /// <summary>Lets the frontend verify a stored token is still valid and the user still has admin access.</summary>
        [HttpGet("me")]
        [Authorize(Policy = "Admin")]
        public ActionResult<object> Me() =>
            Ok(new { email = User.FindFirstValue(ClaimTypes.Email), role = User.FindFirstValue(ClaimTypes.Role) });
    }
}
