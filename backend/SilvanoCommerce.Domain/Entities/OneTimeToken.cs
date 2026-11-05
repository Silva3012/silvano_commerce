namespace SilvanoCommerce.Domain.Entities
{
    /// <summary>
    /// A single-use secret sent in an emailed link (email verification, password reset, staff
    /// invite). Only a hash of the token is stored, so a database leak doesn't expose live links.
    /// </summary>
    /// <remarks>
    /// Deliberately not <see cref="IStoreOwned"/>: a link is redeemed before the redeemer is signed in,
    /// sometimes for a store that isn't active yet (owner email verification), so lookup can't depend
    /// on the request's store. Possessing the token is the proof; <see cref="StoreId"/> records which
    /// store it belongs to.
    /// </remarks>
    public class OneTimeToken
    {
        public Guid Id { get; set; }
        public Guid StoreId { get; set; }
        public OneTimeTokenPurpose Purpose { get; set; }

        /// <summary>The user or customer the token acts on.</summary>
        public Guid SubjectId { get; set; }

        public string TokenHash { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }
        public DateTime? UsedAt { get; set; }
    }
}
