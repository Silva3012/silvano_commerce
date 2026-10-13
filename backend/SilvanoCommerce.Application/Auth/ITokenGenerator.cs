using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Auth
{
    public interface ITokenGenerator
    {
        AccessToken Generate(User user);
    }

    public record AccessToken(string Token, DateTime ExpiresAt);
}
