namespace SilvanoCommerce.Api.Accounts
{
    public static class RateLimits
    {
        /// <summary>
        /// Public endpoints that send an email to whatever address is typed in. Limited per client IP so
        /// they can't be used to flood someone's inbox from our sending domain.
        /// </summary>
        public const string EmailSending = "email-sending";
    }
}
