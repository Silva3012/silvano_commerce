using SilvanoCommerce.Application.Email;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Email
{
    public class EmailLayoutTests
    {
        [Fact]
        public void Build_IncludesEveryPartInBothBodies()
        {
            var message = EmailLayout.Build(
                "owner@example.com", "Verify your email", "Welcome",
                ["First paragraph.", "Second paragraph."],
                new EmailAction("Verify email", "https://example.com/verify?token=abc"),
                "Didn't sign up? Ignore this email.");

            Assert.Equal("owner@example.com", message.To);
            Assert.Equal("Verify your email", message.Subject);
            foreach (var part in new[] { "Welcome", "First paragraph.", "Second paragraph.", "Verify email",
                         "https://example.com/verify?token=abc", "Didn't sign up? Ignore this email." })
            {
                Assert.Contains(part, message.TextBody);
            }
            Assert.Contains("href=\"https://example.com/verify?token=abc\"", message.HtmlBody);
            Assert.Contains("Second paragraph.", message.HtmlBody);
        }

        [Fact]
        public void Build_HtmlEncodesUserSuppliedText()
        {
            // A store name is typed by whoever signs up, so it must not be able to inject markup.
            var message = EmailLayout.Build(
                "a@example.com", "Hi", "<script>alert(1)</script> & Co", ["<b>bold</b>"]);

            Assert.DoesNotContain("<script>", message.HtmlBody);
            Assert.DoesNotContain("<b>", message.HtmlBody);
            Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt; &amp; Co", message.HtmlBody);
            Assert.Contains("<script>alert(1)</script> & Co", message.TextBody);
        }

        [Fact]
        public void Build_WithoutAction_HasNoLink()
        {
            var message = EmailLayout.Build("a@example.com", "Hi", "Heading", ["Body."]);

            Assert.DoesNotContain("<a ", message.HtmlBody);
        }
    }
}
