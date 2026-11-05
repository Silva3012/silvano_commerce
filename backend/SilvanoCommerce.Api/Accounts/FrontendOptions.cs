namespace SilvanoCommerce.Api.Accounts
{
    public class FrontendOptions
    {
        public const string SectionName = "Frontend";

        /// <summary>The storefront's public URL (e.g. "http://localhost:3000"), used in emailed links.</summary>
        public string BaseUrl { get; set; } = string.Empty;
    }
}
