using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Domain.Entities;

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

            return SignIn(user);
        }

        /// <summary>Issues a session for a user whose identity was already proven another way (e.g. an emailed link).</summary>
        public LoginResponse SignIn(User user)
        {
            var token = tokenGenerator.Generate(TokenSubject.For(user));
            return new LoginResponse(token.Token, token.ExpiresAt, user.Email, user.Role.ToString());
        }
    }
}
