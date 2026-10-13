namespace SilvanoCommerce.Api.Auth
{
    public class JwtOptions
    {
        public const string SectionName = "Jwt";

        /// <summary>Signing key (>= 32 bytes). Supplied via env var <c>Jwt__Secret</c> outside Development; never committed.</summary>
        public string Secret { get; set; } = string.Empty;
        public string Issuer { get; set; } = "silvano-commerce";
        public string Audience { get; set; } = "silvano-commerce-admin";
        public int ExpiryMinutes { get; set; } = 60;
    }
}
