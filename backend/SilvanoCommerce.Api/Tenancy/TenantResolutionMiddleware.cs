using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Stores;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Api.Tenancy
{
    /// <summary>
    /// Decides which store every API request is for. Store-scoped routes must send the store's slug in
    /// the <c>X-Store</c> header; an unknown or inactive store is a 404, and a signed-in user's token
    /// must belong to that same store (otherwise 403). Platform-level routes (<c>/api/stores</c>) run
    /// without a store.
    /// </summary>
    public class TenantResolutionMiddleware(RequestDelegate next)
    {
        public const string HeaderName = "X-Store";

        public async Task InvokeAsync(HttpContext context, ITenantContext tenant, StoreService stores)
        {
            var path = context.Request.Path;
            if (!path.StartsWithSegments("/api") || path.StartsWithSegments("/api/stores"))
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
            await next(context);
        }

        private static Task WriteProblem(HttpContext context, int status, string detail)
        {
            context.Response.StatusCode = status;
            return context.Response.WriteAsJsonAsync(new { status, detail });
        }
    }
}
