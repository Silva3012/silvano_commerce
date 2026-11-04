using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SilvanoCommerce.Application.Auth;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Api.Auth
{
    public class JwtTokenGenerator(IOptions<JwtOptions> options) : ITokenGenerator
    {
        private readonly JwtOptions _options = options.Value;

        public AccessToken Generate(User user)
        {
            var expiresAt = DateTime.UtcNow.AddMinutes(_options.ExpiryMinutes);
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Secret));

            var descriptor = new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                    new Claim(ClaimTypes.Email, user.Email),
                    new Claim(ClaimTypes.Role, user.Role.ToString()),
                    // Binds the token to one store; TenantResolutionMiddleware rejects it on any other.
                    new Claim(TenantClaims.StoreId, user.StoreId.ToString()),
                ]),
                Issuer = _options.Issuer,
                Audience = _options.Audience,
                Expires = expiresAt,
                SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
            };

            return new AccessToken(new JsonWebTokenHandler().CreateToken(descriptor), expiresAt);
        }
    }
}
