using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;

namespace SilvanoCommerce.Application.Auth
{
    public class AuthService(IAppDbContext dbContext, IPasswordHasher passwordHasher, ITokenGenerator tokenGenerator)
    {
        /// <summary>
        /// Returns null for any failure (unknown email or wrong password) so callers cannot
        /// distinguish the two and probe which emails are registered.
        /// </summary>
        public async Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
        {
            var email = request.Email.Trim().ToLowerInvariant();
            var user = await dbContext.Users.SingleOrDefaultAsync(u => u.Email.ToLower() == email, cancellationToken);

            if (user is null || !passwordHasher.Verify(user.PasswordHash, request.Password))
            {
                return null;
            }

            var token = tokenGenerator.Generate(user);
            return new LoginResponse(token.Token, token.ExpiresAt, user.Email, user.Role.ToString());
        }
    }
}
