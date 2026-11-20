using Microsoft.Extensions.Options;
using SilvanoCommerce.Application.Accounts;

namespace SilvanoCommerce.Api.Accounts
{
    /// <summary>Emailed links point at the frontend pages that handle them (each shows a confirm button).</summary>
    public class FrontendAccountLinks(IOptions<FrontendOptions> options) : IAccountLinks
    {
        private string Base => options.Value.BaseUrl.TrimEnd('/');

        public string StoreVerification(string token) =>
            $"{Base}/signup/verify?token={Uri.EscapeDataString(token)}";

        public string StaffInvite(string storeSlug, string token) =>
            $"{Base}/s/{Uri.EscapeDataString(storeSlug)}/admin/accept-invite?token={Uri.EscapeDataString(token)}";

        public string PasswordReset(string storeSlug, string token) =>
            $"{Base}/s/{Uri.EscapeDataString(storeSlug)}/admin/reset-password?token={Uri.EscapeDataString(token)}";

        public string CustomerSetPassword(string storeSlug, string token) =>
            $"{Base}/s/{Uri.EscapeDataString(storeSlug)}/account/set-password?token={Uri.EscapeDataString(token)}";

        public string CustomerPasswordReset(string storeSlug, string token) =>
            $"{Base}/s/{Uri.EscapeDataString(storeSlug)}/account/reset-password?token={Uri.EscapeDataString(token)}";

        public string CustomerOrders(string storeSlug) =>
            $"{Base}/s/{Uri.EscapeDataString(storeSlug)}/account";

        public string AdminOrder(string storeSlug, Guid orderId) =>
            $"{Base}/s/{Uri.EscapeDataString(storeSlug)}/admin/orders/{orderId}";

        public string OrderStatus(string storeSlug, Guid orderId, string key) =>
            $"{Base}/s/{Uri.EscapeDataString(storeSlug)}/orders/{orderId}?key={Uri.EscapeDataString(key)}";
    }
}
