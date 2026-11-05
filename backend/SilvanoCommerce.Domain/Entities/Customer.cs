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
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>Null for guests. Set only through an emailed link, so having one proves the email is theirs.</summary>
        public string? PasswordHash { get; set; }

        /// <summary>When they proved they own the email (by using the link that set their password).</summary>
        public DateTime? EmailVerifiedAt { get; set; }

        public ICollection<Order> Orders { get; set; } = [];
    }
}
