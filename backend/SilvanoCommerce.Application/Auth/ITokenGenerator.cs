using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Auth
{
    public interface ITokenGenerator
    {
        AccessToken Generate(TokenSubject subject);
    }

    public record AccessToken(string Token, DateTime ExpiresAt);

    /// <summary>Who a session token is for: store staff (Owner/Staff) or a shopper (Customer).</summary>
    public record TokenSubject(Guid Id, Guid StoreId, string Email, string Role)
    {
        public static TokenSubject For(User user) => new(user.Id, user.StoreId, user.Email, user.Role.ToString());

        public static TokenSubject For(Customer customer) => new(customer.Id, customer.StoreId, customer.Email, Roles.Customer);
    }

    public static class Roles
    {
        /// <summary>A shopper with an account. Not a <see cref="UserRole"/>: customers aren't store staff.</summary>
        public const string Customer = "Customer";
    }
}
