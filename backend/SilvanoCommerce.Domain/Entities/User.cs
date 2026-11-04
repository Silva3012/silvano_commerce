namespace SilvanoCommerce.Domain.Entities
{
    /// <summary>An administrative user. Storefront customers are guests and have no account (see <see cref="Customer"/>).</summary>
    public class User : IStoreOwned
    {
        public Guid Id { get; set; }
        public Guid StoreId { get; set; }
        public string Email { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public UserRole Role { get; set; } = UserRole.Admin;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
