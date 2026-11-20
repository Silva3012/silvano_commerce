using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SilvanoCommerce.Api.Accounts;
using SilvanoCommerce.Api.Auth;
using SilvanoCommerce.Application.Auth;
using SilvanoCommerce.Application.Customers;
using SilvanoCommerce.Application.Orders;

namespace SilvanoCommerce.Api.Controllers
{
    /// <summary>Shopper accounts for the store in X-Store. Separate from /api/auth, which is for store staff.</summary>
    [ApiController]
    [Route("api/account")]
    public class CustomerAccountController(CustomerAccountService accounts, OrderService orders, OrderTrackingService tracking) : ControllerBase
    {
        /// <summary>Always 202: emails a link to choose a password (or a sign-in reminder if they already have an account).</summary>
        [HttpPost("register")]
        [EnableRateLimiting(RateLimits.EmailSending)]
        public async Task<IActionResult> Register(CustomerRegistrationRequest request, CancellationToken cancellationToken)
        {
            await accounts.RegisterAsync(request, cancellationToken);
            return Accepted();
        }

        public record SetPasswordRequest([Required] string Token, [Required] string Password);

        /// <summary>Finishes registration from the emailed link and returns a signed-in session.</summary>
        [HttpPost("set-password")]
        public async Task<ActionResult<LoginResponse>> SetPassword(SetPasswordRequest request, CancellationToken cancellationToken)
        {
            try
            {
                var login = await accounts.SetPasswordAsync(request.Token, request.Password, cancellationToken);
                return login is null ? BadRequest("This link is invalid or has expired.") : Ok(login);
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpPost("login")]
        public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
        {
            var login = await accounts.LoginAsync(request, cancellationToken);
            return login is null ? Unauthorized("Invalid email or password.") : Ok(login);
        }

        public record ForgotPasswordRequest([Required, MaxLength(320)] string Email);

        /// <summary>Always 202, whether or not the address has an account.</summary>
        [HttpPost("forgot-password")]
        [EnableRateLimiting(RateLimits.EmailSending)]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken cancellationToken)
        {
            await accounts.RequestPasswordResetAsync(request.Email, cancellationToken);
            return Accepted();
        }

        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword(SetPasswordRequest request, CancellationToken cancellationToken)
        {
            try
            {
                return await accounts.ResetPasswordAsync(request.Token, request.Password, cancellationToken)
                    ? NoContent()
                    : BadRequest("This link is invalid or has expired.");
            }
            catch (ValidationException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpGet("me")]
        [Authorize(Policy = Policies.Customer)]
        public async Task<ActionResult<CustomerProfileDto>> Me(CancellationToken cancellationToken)
        {
            var profile = await accounts.GetProfileAsync(User.UserId()!.Value, cancellationToken);
            return profile is null ? Unauthorized() : Ok(profile);
        }

        /// <summary>The signed-in customer gives or withdraws consent to marketing from this store.</summary>
        [HttpPut("marketing-consent")]
        [Authorize(Policy = Policies.Customer)]
        public async Task<IActionResult> SetMarketingConsent(MarketingConsentRequest request, CancellationToken cancellationToken) =>
            await accounts.SetMarketingConsentAsync(User.UserId()!.Value, request.Consent, cancellationToken)
                ? NoContent()
                : Unauthorized();

        /// <summary>The signed-in customer's own orders, including any placed as a guest with the same email.</summary>
        [HttpGet("orders")]
        [Authorize(Policy = Policies.Customer)]
        public async Task<ActionResult<List<OrderDto>>> Orders(CancellationToken cancellationToken) =>
            // Each with its status page key, so the account page can link to it.
            Ok(tracking.WithStatusKeys(await orders.GetOrdersForCustomerAsync(User.UserId()!.Value, cancellationToken)));
    }
}
