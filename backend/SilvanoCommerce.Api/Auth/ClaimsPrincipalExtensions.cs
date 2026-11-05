using System.Security.Claims;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Api.Auth
{
    public static class ClaimsPrincipalExtensions
    {
        /// <summary>Same membership as the <see cref="Policies.StoreAdmin"/> policy, for endpoints that are public but show more to staff.</summary>
        public static bool IsStoreAdmin(this ClaimsPrincipal user) =>
            user.IsInRole(nameof(UserRole.Owner)) || user.IsInRole(nameof(UserRole.Staff));

        public static Guid? UserId(this ClaimsPrincipal user) =>
            Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
    }
}
