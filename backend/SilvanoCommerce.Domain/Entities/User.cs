namespace SilvanoCommerce.Domain.Entities
{
    /// <summary>Someone who works in a store (its owner or staff). Shoppers are <see cref="Customer"/>s, not users.</summary>
    public class User : IStoreOwned
    {
        public Guid Id { get; set; }
        public Guid StoreId { get; set; }
        public string Email { get; set; } = string.Empty;
        /// <summary>Null until an invited staff member sets their password.</summary>
        public string? PasswordHash { get; set; }
        public UserRole Role { get; set; } = UserRole.Staff;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
