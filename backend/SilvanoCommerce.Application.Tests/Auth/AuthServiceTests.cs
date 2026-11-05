using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Auth;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Auth
{
    public class AuthServiceTests
    {
        private class FakeTokenGenerator : ITokenGenerator
        {
            public AccessToken Generate(TokenSubject subject) => new($"token-for-{subject.Email}", DateTime.UtcNow.AddHours(1));
        }

        private static IAppDbContext CreateContext(string dbName)
        {
            var options = new DbContextOptionsBuilder<TestDbContext>()
                .UseInMemoryDatabase(databaseName: dbName)
                .Options;

            return new TestDbContext(options);
        }

        private static async Task<(AuthService Service, Pbkdf2PasswordHasher Hasher)> CreateServiceWithAdmin(
            string dbName, string email = "admin@example.com", string password = "correct-horse")
        {
            var dbContext = CreateContext(dbName);
            var hasher = new Pbkdf2PasswordHasher();
            dbContext.Users.Add(new User
            {
                Id = Guid.NewGuid(),
                Email = email,
                PasswordHash = hasher.Hash(password),
                Role = UserRole.Owner,
            });
            await dbContext.SaveChangesAsync();

            return (new AuthService(dbContext, hasher, new FakeTokenGenerator()), hasher);
        }

        [Fact]
        public async Task LoginAsync_ValidCredentials_ReturnsTokenAndRole()
        {
            var (service, _) = await CreateServiceWithAdmin(nameof(LoginAsync_ValidCredentials_ReturnsTokenAndRole));

            var result = await service.LoginAsync(new LoginRequest("admin@example.com", "correct-horse"));

            Assert.NotNull(result);
            Assert.Equal("token-for-admin@example.com", result!.AccessToken);
            Assert.Equal("Owner", result.Role);
        }

        [Fact]
        public async Task LoginAsync_EmailIsCaseInsensitive()
        {
            var (service, _) = await CreateServiceWithAdmin(nameof(LoginAsync_EmailIsCaseInsensitive));

            var result = await service.LoginAsync(new LoginRequest("  ADMIN@Example.com ", "correct-horse"));

            Assert.NotNull(result);
        }

        [Fact]
        public async Task LoginAsync_WrongPassword_ReturnsNull()
        {
            var (service, _) = await CreateServiceWithAdmin(nameof(LoginAsync_WrongPassword_ReturnsNull));

            var result = await service.LoginAsync(new LoginRequest("admin@example.com", "wrong"));

            Assert.Null(result);
        }

        [Fact]
        public async Task LoginAsync_UnknownEmail_ReturnsNull()
        {
            var (service, _) = await CreateServiceWithAdmin(nameof(LoginAsync_UnknownEmail_ReturnsNull));

            var result = await service.LoginAsync(new LoginRequest("nobody@example.com", "correct-horse"));

            Assert.Null(result);
        }

        [Fact]
        public void StoredPasswordHash_IsNotThePlaintextPassword()
        {
            var hasher = new Pbkdf2PasswordHasher();

            var hash = hasher.Hash("correct-horse");

            Assert.DoesNotContain("correct-horse", hash);
            Assert.True(hasher.Verify(hash, "correct-horse"));
            Assert.False(hasher.Verify(hash, "Correct-horse"));
        }

        [Fact]
        public void Hash_SamePasswordTwice_ProducesDifferentHashes()
        {
            var hasher = new Pbkdf2PasswordHasher();

            Assert.NotEqual(hasher.Hash("pw"), hasher.Hash("pw"));
        }

        [Theory]
        [InlineData("")]
        [InlineData("not-a-hash")]
        [InlineData("v1.abc.def.ghi")]
        [InlineData("v1.1000.!!!.???")]
        public void Verify_MalformedHash_ReturnsFalseInsteadOfThrowing(string malformed)
        {
            Assert.False(new Pbkdf2PasswordHasher().Verify(malformed, "pw"));
        }
    }
}
