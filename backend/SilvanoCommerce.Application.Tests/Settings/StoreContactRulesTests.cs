using System.ComponentModel.DataAnnotations;
using SilvanoCommerce.Application.Settings;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Settings
{
    public class StoreContactRulesTests
    {
        [Fact]
        public void EmptyAndBlankFields_BecomeNull()
        {
            var result = StoreContactRules.Normalise(new StoreContactDetails(Email: "  ", Phone: "", Address: null));

            Assert.Equal(StoreContactDetails.Empty, result);
        }

        [Fact]
        public void ValidDetails_AreTrimmed()
        {
            var result = StoreContactRules.Normalise(new StoreContactDetails(
                Email: " hello@amojo.africa ", Phone: " 021 555 0123 ", WhatsApp: "+27 82 123 4567",
                Address: " 12 Long Street\nCape Town "));

            Assert.Equal("hello@amojo.africa", result.Email);
            Assert.Equal("021 555 0123", result.Phone);
            Assert.Equal("+27 82 123 4567", result.WhatsApp);
            Assert.Equal("12 Long Street\nCape Town", result.Address);
        }

        [Theory]
        [InlineData("instagram.com/amojo.africa", "https://instagram.com/amojo.africa")]
        [InlineData("https://www.instagram.com/amojo.africa/", "https://www.instagram.com/amojo.africa/")]
        [InlineData("http://instagram.com/amojo?igsh=abc", "https://instagram.com/amojo?igsh=abc")]
        [InlineData("https://m.instagram.com/amojo", "https://m.instagram.com/amojo")]
        public void InstagramLinks_AreAcceptedAsHttps(string input, string expected)
        {
            Assert.Equal(expected, StoreContactRules.Normalise(new StoreContactDetails(InstagramUrl: input)).InstagramUrl);
        }

        [Fact]
        public void EachPlatform_AcceptsItsOwnHosts()
        {
            var result = StoreContactRules.Normalise(new StoreContactDetails(
                FacebookUrl: "fb.com/amojo", TikTokUrl: "https://www.tiktok.com/@amojo", YouTubeUrl: "https://youtube.com/@amojo"));

            Assert.Equal("https://fb.com/amojo", result.FacebookUrl);
            Assert.Equal("https://www.tiktok.com/@amojo", result.TikTokUrl);
            Assert.Equal("https://youtube.com/@amojo", result.YouTubeUrl);
        }

        [Theory]
        [InlineData("https://evil.example/amojo")]            // another site
        [InlineData("https://instagram.com.evil.example/x")]  // lookalike host
        [InlineData("https://instagram.com@evil.example/x")]  // user info trick
        [InlineData("javascript:alert(1)")]
        [InlineData("https://instagram.com/")]                // just the home page
        [InlineData("https://www.tiktok.com/@amojo")]          // right link, wrong platform
        [InlineData("ftp://instagram.com/amojo")]
        public void BadInstagramLinks_AreRejected(string input)
        {
            var ex = Assert.Throws<ValidationException>(() => StoreContactRules.Normalise(new StoreContactDetails(InstagramUrl: input)));
            Assert.Contains("Instagram", ex.Message);
        }

        [Theory]
        [InlineData("not-an-email")]
        [InlineData("two words@amojo.africa")]
        public void BadEmail_IsRejected(string email)
        {
            Assert.Throws<ValidationException>(() => StoreContactRules.Normalise(new StoreContactDetails(Email: email)));
        }

        [Theory]
        [InlineData("call me")]
        [InlineData("123")]
        [InlineData("+27 82 123 4567 ext 9999999")]
        public void BadPhone_IsRejected(string phone)
        {
            Assert.Throws<ValidationException>(() => StoreContactRules.Normalise(new StoreContactDetails(Phone: phone)));
        }

        [Fact]
        public void WhatsApp_NeedsTheCountryCode()
        {
            var ex = Assert.Throws<ValidationException>(() => StoreContactRules.Normalise(new StoreContactDetails(WhatsApp: "082 123 4567")));
            Assert.Contains("country code", ex.Message);
        }

        [Fact]
        public void TooLongAddress_IsRejected()
        {
            Assert.Throws<ValidationException>(() =>
                StoreContactRules.Normalise(new StoreContactDetails(Address: new string('x', StoreContactRules.MaxAddressLength + 1))));
        }
    }
}
