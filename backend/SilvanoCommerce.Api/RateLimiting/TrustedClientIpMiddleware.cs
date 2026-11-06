using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace SilvanoCommerce.Api.RateLimiting
{
    /// <summary>
    /// Most storefront requests reach the API from the Next.js server, not the shopper's browser, so the
    /// connection IP is the frontend's for everyone. The frontend passes the shopper's real IP in
    /// <c>X-Client-IP</c> together with a secret only it knows (<c>X-Frontend-Key</c>). When the secret
    /// matches, that IP becomes the request's client IP, so per-IP rate limits apply per shopper. Without
    /// the secret the header is ignored: anyone else could put any IP in it.
    /// </summary>
    public class TrustedClientIpMiddleware(RequestDelegate next, IConfiguration configuration)
    {
        public const string ClientIpHeader = "X-Client-IP";
        public const string FrontendKeyHeader = "X-Frontend-Key";

        private readonly byte[] _key = Encoding.UTF8.GetBytes(configuration["Frontend:ProxyKey"] ?? string.Empty);

        public Task InvokeAsync(HttpContext context)
        {
            if (_key.Length > 0
                && context.Request.Headers.TryGetValue(FrontendKeyHeader, out var presented)
                && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(presented.ToString()), _key)
                && IPAddress.TryParse(context.Request.Headers[ClientIpHeader].ToString(), out var clientIp))
            {
                context.Connection.RemoteIpAddress = clientIp;
            }
            return next(context);
        }
    }
}
