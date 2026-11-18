using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Api.Auth;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Auth;
using SilvanoCommerce.Application.Stores;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Api.Tenancy
{
    /// <summary>
    /// Decides which store every API request is for. Store-scoped routes must send the store's slug in
    /// the <c>X-Store</c> header; an unknown or inactive store is a 404, and a signed-in user's token
    /// must belong to that same store (otherwise 403), and its user must still exist there (otherwise
    /// 401 - a removed staff member's token stops working straight away rather than at expiry).
    /// Platform-level routes (<c>/api/stores</c>) and payment gateway notifications run without a store.
    /// </summary>
    public class TenantResolutionMiddleware(RequestDelegate next)
    {
        public const string HeaderName = "X-Store";

        public async Task InvokeAsync(HttpContext context, ITenantContext tenant, StoreService stores, IAppDbContext db)
        {
            var path = context.Request.Path;
            // Payment gateways post their confirmations with no store header; the order they name decides the store.
            if (!path.StartsWithSegments("/api") || path.StartsWithSegments("/api/stores")
                || path.StartsWithSegments("/api/payment-notifications")
                // Mail apps' one-click unsubscribe carries no store header; the token in the link names the store.
                || path.StartsWithSegments("/api/unsubscribe/one-click"))
            {
                await next(context);
                return;
            }

            var slug = context.Request.Headers[HeaderName].ToString();
            if (string.IsNullOrWhiteSpace(slug))
            {
                await WriteProblem(context, StatusCodes.Status400BadRequest, $"The {HeaderName} header is required.");
                return;
            }

            var store = await stores.GetBySlugAsync(slug, context.RequestAborted);
            if (store is null || store.Status != nameof(StoreStatus.Active))
            {
                await WriteProblem(context, StatusCodes.Status404NotFound, "Store not found.");
                return;
            }

            if (context.User.Identity?.IsAuthenticated == true
                && context.User.FindFirst(TenantClaims.StoreId)?.Value != store.Id.ToString())
            {
                await WriteProblem(context, StatusCodes.Status403Forbidden, "This sign-in is for a different store.");
                return;
            }

            tenant.SetStore(store.Id);

            if (context.User.Identity?.IsAuthenticated == true)
            {
                var userId = context.User.UserId();
                // Filtered to this store by the query filter, now that the store is set. Shoppers are
                // customers with a password; everyone else signed in is store staff.
                var stillValid = userId is not null && (context.User.IsInRole(Roles.Customer)
                    ? await db.Customers.AnyAsync(c => c.Id == userId && c.PasswordHash != null, context.RequestAborted)
                    : await db.Users.AnyAsync(u => u.Id == userId, context.RequestAborted));
                if (!stillValid)
                {
                    await WriteProblem(context, StatusCodes.Status401Unauthorized, "This sign-in is no longer valid.");
                    return;
                }
            }

            await next(context);
        }

        private static Task WriteProblem(HttpContext context, int status, string detail)
        {
            context.Response.StatusCode = status;
            return context.Response.WriteAsJsonAsync(new { status, detail });
        }
    }
}
