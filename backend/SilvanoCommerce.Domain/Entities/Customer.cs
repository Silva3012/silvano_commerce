namespace SilvanoCommerce.Domain.Entities
{
    /// <summary>
    /// A shopper in one store. Every order creates or reuses one by email, so most customers are
    /// guests; those who register also have a password.
    /// </summary>
    public class Customer : IStoreOwned
    {
        public Guid Id { get; set; }
        public Guid StoreId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        /// <summary>
        /// The phone number from their latest order, in international form (+27821234567). For the store to contact them
        /// about orders only: marketing consent covers email, not this. Null for customers from before it was asked.
        /// </summary>
        public string? Phone { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>Null for guests. Set only through an emailed link, so having one proves the email is theirs.</summary>
        public string? PasswordHash { get; set; }

        /// <summary>When they proved they own the email (by using the link that set their password).</summary>
        public DateTime? EmailVerifiedAt { get; set; }

        /// <summary>
        /// When they agreed to receive marketing from this store (a box they ticked themselves; POPIA needs opt-in).
        /// Null means no consent. Withdrawing clears it and records <see cref="MarketingConsentWithdrawnAt"/>.
        /// </summary>
        public DateTime? MarketingConsentAt { get; set; }

        /// <summary>When they last withdrew marketing consent, kept as a record after the consent itself is cleared.</summary>
        public DateTime? MarketingConsentWithdrawnAt { get; set; }

        public bool HasMarketingConsent => MarketingConsentAt is not null;

        /// <summary>Records consent if they don't already have it (the original date is kept).</summary>
        public void GiveMarketingConsent(DateTime now) => MarketingConsentAt ??= now;

        public void WithdrawMarketingConsent(DateTime now)
        {
            if (MarketingConsentAt is null) return;
            MarketingConsentAt = null;
            MarketingConsentWithdrawnAt = now;
        }

        public ICollection<Order> Orders { get; set; } = [];
    }
}
