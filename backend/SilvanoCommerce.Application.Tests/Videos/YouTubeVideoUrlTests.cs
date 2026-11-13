using SilvanoCommerce.Application.Videos;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Videos
{
    public class YouTubeVideoUrlTests
    {
        private const string Id = "dQw4w9WgXcQ";

        [Theory]
        [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ")]
        [InlineData("https://youtube.com/watch?v=dQw4w9WgXcQ")]
        [InlineData("http://www.youtube.com/watch?v=dQw4w9WgXcQ")]
        [InlineData("https://m.youtube.com/watch?v=dQw4w9WgXcQ")]
        [InlineData("https://music.youtube.com/watch?v=dQw4w9WgXcQ")]
        [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ&list=PL123&t=42s")]
        [InlineData("https://www.youtube.com/watch?feature=share&v=dQw4w9WgXcQ")]
        [InlineData("https://youtu.be/dQw4w9WgXcQ")]
        [InlineData("https://youtu.be/dQw4w9WgXcQ?si=abc123&t=10")]
        [InlineData("https://www.youtube.com/shorts/dQw4w9WgXcQ")]
        [InlineData("https://www.youtube.com/embed/dQw4w9WgXcQ")]
        [InlineData("https://www.youtube.com/live/dQw4w9WgXcQ")]
        [InlineData("https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ")]
        [InlineData("youtu.be/dQw4w9WgXcQ")]
        [InlineData("www.youtube.com/watch?v=dQw4w9WgXcQ")]
        [InlineData("  https://youtu.be/dQw4w9WgXcQ  ")]
        public void TryParse_AcceptedForms_ReturnTheVideoId(string input)
        {
            Assert.True(YouTubeVideoUrl.TryParse(input, out var videoId));
            Assert.Equal(Id, videoId);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("dQw4w9WgXcQ")]                                            // a bare id isn't a link
        [InlineData("https://vimeo.com/123456789")]                            // another host
        [InlineData("https://youtube.com.evil.example/watch?v=dQw4w9WgXcQ")]   // lookalike host
        [InlineData("https://evil.example/youtu.be/dQw4w9WgXcQ")]
        [InlineData("https://www.youtube.com/watch")]                          // missing v
        [InlineData("https://www.youtube.com/playlist?list=PL1234567890")]     // a playlist, not a video
        [InlineData("https://www.youtube.com/@somechannel")]
        [InlineData("https://www.youtube.com/watch?v=short")]                  // id too short
        [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQX")]           // id too long
        [InlineData("https://www.youtube.com/watch?v=dQw4w9Wg%3CQ")]           // character outside the id alphabet
        [InlineData("https://youtu.be/dQw4w9WgXcQ/extra")]
        [InlineData("javascript:alert(1)")]
        [InlineData("ftp://youtube.com/watch?v=dQw4w9WgXcQ")]
        [InlineData("<iframe width=\"560\" src=\"https://www.youtube.com/embed/dQw4w9WgXcQ\"></iframe>")]
        public void TryParse_RejectedInputs_ReturnFalse(string? input)
        {
            Assert.False(YouTubeVideoUrl.TryParse(input, out var videoId));
            Assert.Equal(string.Empty, videoId);
        }

        [Fact]
        public void TryParse_InputOverTheLengthLimit_IsRejected()
        {
            var input = "https://www.youtube.com/watch?v=dQw4w9WgXcQ&pad=" + new string('a', YouTubeVideoUrl.MaxInputLength);

            Assert.False(YouTubeVideoUrl.TryParse(input, out _));
        }

        [Fact]
        public void WatchUrl_BuildsTheCanonicalAddress()
        {
            Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ", YouTubeVideoUrl.WatchUrl(Id));
        }
    }
}
