using System.Net.Http.Json;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Infrastructure.Email;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    /// <summary>
    /// Sends real mail over SMTP into a throwaway Mailpit container (the same catcher docker-compose
    /// runs locally) and reads it back through Mailpit's API.
    /// </summary>
    public class EmailDeliveryTests : IAsyncLifetime
    {
        private readonly IContainer _mailpit = new ContainerBuilder()
            .WithImage("axllent/mailpit:v1.27")
            .WithPortBinding(1025, true)
            .WithPortBinding(8025, true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(8025).ForPath("/livez")))
            .Build();

        public Task InitializeAsync() => _mailpit.StartAsync();

        public async Task DisposeAsync() => await _mailpit.DisposeAsync();

        private SmtpEmailSender Sender(int? port = null) => new(
            Options.Create(new EmailOptions
            {
                Provider = "Smtp",
                FromAddress = "no-reply@silvano.local",
                FromName = "Silvano Commerce",
                Smtp = new EmailOptions.SmtpOptions { Host = _mailpit.Hostname, Port = port ?? _mailpit.GetMappedPublicPort(1025) },
            }),
            NullLogger<SmtpEmailSender>.Instance);

        [Fact]
        public async Task SmtpSender_DeliversBothBodies()
        {
            var message = EmailLayout.Build(
                "owner@example.com", "Verify your email", "Welcome to Crumb & Co", ["Confirm your address."],
                new EmailAction("Verify email", "https://example.com/verify?token=abc"));

            await Sender().SendAsync(message);

            using var http = new HttpClient { BaseAddress = new Uri($"http://{_mailpit.Hostname}:{_mailpit.GetMappedPublicPort(8025)}") };
            var list = await http.GetFromJsonAsync<JsonElement>("/api/v1/messages");
            var summary = Assert.Single(list.GetProperty("messages").EnumerateArray());
            Assert.Equal("Verify your email", summary.GetProperty("Subject").GetString());
            Assert.Equal("owner@example.com", summary.GetProperty("To")[0].GetProperty("Address").GetString());
            Assert.Equal("no-reply@silvano.local", summary.GetProperty("From").GetProperty("Address").GetString());

            var full = await http.GetFromJsonAsync<JsonElement>($"/api/v1/message/{summary.GetProperty("ID").GetString()}");
            Assert.Contains("https://example.com/verify?token=abc", full.GetProperty("Text").GetString());
            Assert.Contains("Welcome to Crumb &amp; Co", full.GetProperty("HTML").GetString());
        }

        [Fact]
        public async Task SmtpSender_SendsTheReplyToAddress_AndExtraHeaders()
        {
            var message = EmailLayout.Build("fan@example.com", "Winter line-up", "Winter line-up", ["Announcing soon."]) with
            {
                ReplyTo = "hello@crumb.test",
                Headers = new Dictionary<string, string>
                {
                    ["List-Unsubscribe"] = "<https://api.example.com/api/unsubscribe/one-click?token=abc>",
                    ["List-Unsubscribe-Post"] = "List-Unsubscribe=One-Click",
                },
            };

            await Sender().SendAsync(message);

            using var http = new HttpClient { BaseAddress = new Uri($"http://{_mailpit.Hostname}:{_mailpit.GetMappedPublicPort(8025)}") };
            var list = await http.GetFromJsonAsync<JsonElement>("/api/v1/messages");
            var id = list.GetProperty("messages").EnumerateArray()
                .Single(m => m.GetProperty("Subject").GetString() == "Winter line-up").GetProperty("ID").GetString();
            var headers = await http.GetFromJsonAsync<JsonElement>($"/api/v1/message/{id}/headers");
            Assert.Equal("<https://api.example.com/api/unsubscribe/one-click?token=abc>", headers.GetProperty("List-Unsubscribe")[0].GetString());
            Assert.Equal("List-Unsubscribe=One-Click", headers.GetProperty("List-Unsubscribe-Post")[0].GetString());
            Assert.Contains("hello@crumb.test", headers.GetProperty("Reply-To")[0].GetString());
        }

        [Fact]
        public async Task SmtpSender_UnreachableServer_ThrowsEmailUnavailable()
        {
            var message = EmailLayout.Build("a@example.com", "Hi", "Hi", ["Body."]);

            // Nothing listens on port 1 - the connection is refused straight away.
            await Assert.ThrowsAsync<EmailUnavailableException>(() => Sender(port: 1).SendAsync(message));
        }
    }
}
