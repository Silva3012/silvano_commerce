using Microsoft.Extensions.Options;
using SilvanoCommerce.Api.Accounts;
using SilvanoCommerce.Application.Payments;

namespace SilvanoCommerce.Api.Payments
{
    public class PublicApiOptions
    {
        public const string SectionName = "Api";

        /// <summary>This API's public URL (e.g. "https://ca-…-api.….azurecontainerapps.io"), which payment gateways post their confirmations to.</summary>
        public string PublicBaseUrl { get; set; } = string.Empty;
    }

    /// <summary>The shopper comes back to frontend pages; the gateway's confirmation comes to this API.</summary>
    public class FrontendPaymentLinks(IOptions<FrontendOptions> frontend, IOptions<PublicApiOptions> api) : IPaymentLinks
    {
        private string Frontend => frontend.Value.BaseUrl.TrimEnd('/');

        public string CheckoutComplete(string storeSlug, Guid orderId) =>
            $"{Frontend}/s/{Uri.EscapeDataString(storeSlug)}/checkout/complete?order={orderId}";

        public string CheckoutCancelled(string storeSlug, Guid orderId) =>
            $"{Frontend}/s/{Uri.EscapeDataString(storeSlug)}/checkout/cancelled?order={orderId}";

        public string Notify(string provider) =>
            $"{api.Value.PublicBaseUrl.TrimEnd('/')}/api/payment-notifications/{Uri.EscapeDataString(provider.ToLowerInvariant())}";
    }
}
