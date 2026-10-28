using SilvanoCommerce.Application.Auth;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Auth
{
    public class Pbkdf2PasswordHasherTests
    {
        private readonly Pbkdf2PasswordHasher _hasher = new();

        [Fact]
        public void Verify_NullHash_ReturnsFalseWithoutThrowing()
        {
            Assert.False(_hasher.Verify(null, "anything"));
        }

        [Fact]
        public void Verify_EmptyHash_ReturnsFalseWithoutThrowing()
        {
            Assert.False(_hasher.Verify(string.Empty, "anything"));
        }

        [Fact]
        public void Verify_CorrectPassword_ReturnsTrue()
        {
            var hash = _hasher.Hash("correct-horse");
            Assert.True(_hasher.Verify(hash, "correct-horse"));
        }

        [Fact]
        public void Verify_WrongPassword_ReturnsFalse()
        {
            var hash = _hasher.Hash("correct-horse");
            Assert.False(_hasher.Verify(hash, "wrong-password"));
        }
    }
}
