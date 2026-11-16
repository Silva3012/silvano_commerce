using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SilvanoCommerce.Application.Auth;
using SilvanoCommerce.Application.Categories;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Products;
using SilvanoCommerce.Application.Stores;
using SilvanoCommerce.Application.Team;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    /// <summary>
    /// Store signup, staff invites and password reset end to end on real Postgres, with emails captured
    /// in memory and their links followed the way a person would.
    /// </summary>
    [Collection("Postgres")]
    public class StoreOnboardingTests(PostgresWebApplicationFactory factory)
    {
        public class CapturingEmailSender : IEmailSender
        {
            private readonly List<EmailMessage> _sent = [];
            public bool Fail { get; set; }

            public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
            {
                if (Fail) throw new EmailUnavailableException("Email could not be sent.");
                lock (_sent) _sent.Add(message);
                return Task.CompletedTask;
            }

            public List<EmailMessage> To(string address)
            {
                lock (_sent) return _sent.Where(m => m.To == address).ToList();
            }

            /// <summary>The token from the newest email to that address.</summary>
            public string LinkToken(string address) =>
                To(address).Last().TextBody.Split("token=")[1].Split(new[] { '\r', '\n' }, 2)[0];
        }

        private readonly CapturingEmailSender _email = new();
        private WebApplicationFactory<Program>? _app;

        private WebApplicationFactory<Program> App => _app ??= factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(_email);
            }));

        private HttpClient Client(string? store = null, string? bearer = null)
        {
            var client = App.CreateClient();
            client.DefaultRequestHeaders.Remove("X-Store");
            if (store is not null) client.DefaultRequestHeaders.Add("X-Store", store);
            if (bearer is not null) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
            return client;
        }

        private static string NewSlug() => $"shop-{Guid.NewGuid():N}"[..20];

        /// <summary>Signs a store up and opens it through the emailed link, returning the owner's session.</summary>
        private async Task<(string Slug, string OwnerEmail, string OwnerToken)> OpenStoreAsync()
        {
            var slug = NewSlug();
            var ownerEmail = $"owner@{slug}.test";
            var signup = await Client().PostAsJsonAsync("/api/stores", new StoreSignupRequest("Test Shop", slug, ownerEmail, "owner-password-1"));
            Assert.Equal(HttpStatusCode.Accepted, signup.StatusCode);

            var verify = await Client().PostAsJsonAsync("/api/stores/verify", new { token = _email.LinkToken(ownerEmail) });
            Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
            var verified = await verify.Content.ReadFromJsonAsync<StoreVerified>();
            return (slug, ownerEmail, verified!.Login.AccessToken);
        }

        [Fact]
        public async Task Signup_StoreStaysClosedUntilVerified_ThenOwnerIsSignedIn()
        {
            var slug = NewSlug();
            var ownerEmail = $"owner@{slug}.test";

            var signup = await Client().PostAsJsonAsync("/api/stores", new StoreSignupRequest("Test Shop", slug, ownerEmail, "owner-password-1"));
            Assert.Equal(HttpStatusCode.Accepted, signup.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Client(slug).GetAsync("/api/products")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Client().GetAsync($"/api/stores/{slug}")).StatusCode);
            var link = Assert.Single(_email.To(ownerEmail)).TextBody;
            Assert.Contains($"http://localhost:3000/signup/verify?token=", link);

            var verify = await Client().PostAsJsonAsync("/api/stores/verify", new { token = _email.LinkToken(ownerEmail) });
            Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
            var verified = await verify.Content.ReadFromJsonAsync<StoreVerified>();
            Assert.Equal(slug, verified!.Slug);
            Assert.Equal("Owner", verified.Login.Role);

            Assert.Equal(HttpStatusCode.OK, (await Client(slug).GetAsync("/api/products")).StatusCode);
            Assert.Empty((await Client(slug).GetFromJsonAsync<List<ProductDto>>("/api/products"))!);
            var settings = await Client(slug).GetFromJsonAsync<JsonElement>("/api/store-settings");
            Assert.Equal("Test Shop", settings.GetProperty("storeName").GetString());
            Assert.Equal(HttpStatusCode.OK, (await Client(slug, verified.Login.AccessToken).GetAsync("/api/auth/me")).StatusCode);

            var again = await Client().PostAsJsonAsync("/api/stores/verify", new { token = _email.LinkToken(ownerEmail) });
            Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        }

        [Fact]
        public async Task Signup_TakenOrInvalidSlug_IsRejected()
        {
            var taken = await Client().PostAsJsonAsync("/api/stores", new StoreSignupRequest("Copy", "silvano", "x@copy.test", "owner-password-1"));
            var invalid = await Client().PostAsJsonAsync("/api/stores", new StoreSignupRequest("Bad", "Bad Slug!", "x@bad.test", "owner-password-1"));
            var availability = await Client().GetFromJsonAsync<SlugAvailability>("/api/stores/slug-availability/silvano");

            Assert.Equal(HttpStatusCode.BadRequest, taken.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            Assert.False(availability!.Available);
            Assert.Empty(_email.To("x@copy.test"));
        }

        [Fact]
        public async Task Signup_WhenEmailCantBeSent_Returns503AndLeavesTheAddressFree()
        {
            var slug = NewSlug();
            _email.Fail = true;

            var signup = await Client().PostAsJsonAsync("/api/stores", new StoreSignupRequest("Test Shop", slug, $"owner@{slug}.test", "owner-password-1"));

            Assert.Equal(HttpStatusCode.ServiceUnavailable, signup.StatusCode);
            var availability = await Client().GetFromJsonAsync<SlugAvailability>($"/api/stores/slug-availability/{slug}");
            Assert.True(availability!.Available);
        }

        [Fact]
        public async Task ResendVerification_SendsANewLinkThatOpensTheStore_WithoutRevealingWhoOwnsWhat()
        {
            var slug = NewSlug();
            var ownerEmail = $"owner@{slug}.test";
            Assert.Equal(HttpStatusCode.Accepted,
                (await Client().PostAsJsonAsync("/api/stores", new StoreSignupRequest("Test Shop", slug, ownerEmail, "owner-password-1"))).StatusCode);
            var firstToken = _email.LinkToken(ownerEmail);

            // A wrong email or an unknown store gets the same answer, and nobody is emailed.
            var wrongEmail = await Client().PostAsJsonAsync("/api/stores/resend-verification", new ResendStoreVerificationRequest(slug, $"someone@{slug}.test"));
            var unknownStore = await Client().PostAsJsonAsync("/api/stores/resend-verification", new ResendStoreVerificationRequest(NewSlug(), ownerEmail));
            Assert.Equal(HttpStatusCode.Accepted, wrongEmail.StatusCode);
            Assert.Equal(HttpStatusCode.Accepted, unknownStore.StatusCode);
            Assert.Empty(_email.To($"someone@{slug}.test"));
            Assert.Single(_email.To(ownerEmail));

            // No X-Store header: it's a platform route, like signup.
            var resend = await Client().PostAsJsonAsync("/api/stores/resend-verification", new ResendStoreVerificationRequest(slug, ownerEmail));
            Assert.Equal(HttpStatusCode.Accepted, resend.StatusCode);
            Assert.Equal(2, _email.To(ownerEmail).Count);

            // Only the newest link works, and it opens the store.
            Assert.Equal(HttpStatusCode.BadRequest, (await Client().PostAsJsonAsync("/api/stores/verify", new { token = firstToken })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Client().PostAsJsonAsync("/api/stores/verify", new { token = _email.LinkToken(ownerEmail) })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Client().GetAsync($"/api/stores/{slug}")).StatusCode);

            // Once open, asking again sends nothing.
            await Client().PostAsJsonAsync("/api/stores/resend-verification", new ResendStoreVerificationRequest(slug, ownerEmail));
            Assert.Equal(2, _email.To(ownerEmail).Count);
        }

        [Fact]
        public async Task Staff_InvitedAndAccepted_CanRunTheCatalogueButNotSettingsOrTeam_UntilRemoved()
        {
            var (slug, _, ownerToken) = await OpenStoreAsync();
            var owner = Client(slug, ownerToken);
            var staffEmail = $"staff@{slug}.test";

            var invite = await owner.PostAsJsonAsync("/api/team/invites", new InviteStaffRequest(staffEmail));
            Assert.Equal(HttpStatusCode.OK, invite.StatusCode);
            var invited = await invite.Content.ReadFromJsonAsync<TeamMemberDto>();
            Assert.Equal("Invited", invited!.Status);
            Assert.Contains($"/s/{slug}/admin/accept-invite?token=", _email.To(staffEmail).Last().TextBody);

            var accept = await Client(slug).PostAsJsonAsync("/api/auth/accept-invite", new { token = _email.LinkToken(staffEmail), password = "staff-password-1" });
            Assert.Equal(HttpStatusCode.OK, accept.StatusCode);
            var staffToken = (await accept.Content.ReadFromJsonAsync<LoginResponse>())!.AccessToken;
            var staff = Client(slug, staffToken);

            Assert.Equal(HttpStatusCode.Created, (await staff.PostAsJsonAsync("/api/categories", new CreateCategoryRequest("Bread", null))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync("/api/team")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await staff.PutAsJsonAsync("/api/store-settings", new { })).StatusCode);

            var members = await owner.GetFromJsonAsync<List<TeamMemberDto>>("/api/team");
            Assert.Contains(members!, m => m.Email == staffEmail && m.Status == "Active");

            Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/team/{invited.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await staff.GetAsync("/api/auth/me")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await staff.PostAsJsonAsync("/api/categories", new CreateCategoryRequest("Cakes", null))).StatusCode);
        }

        [Fact]
        public async Task Owner_CannotBeRemoved()
        {
            var (slug, ownerEmail, ownerToken) = await OpenStoreAsync();
            var owner = Client(slug, ownerToken);
            var members = await owner.GetFromJsonAsync<List<TeamMemberDto>>("/api/team");
            var self = Assert.Single(members!, m => m.Email == ownerEmail);

            Assert.Equal(HttpStatusCode.BadRequest, (await owner.DeleteAsync($"/api/team/{self.Id}")).StatusCode);
        }

        [Fact]
        public async Task ForgotPassword_ResetsThroughTheEmailedLink_WithoutRevealingUnknownAddresses()
        {
            var (slug, ownerEmail, _) = await OpenStoreAsync();

            var known = await Client(slug).PostAsJsonAsync("/api/auth/forgot-password", new { email = ownerEmail });
            var unknown = await Client(slug).PostAsJsonAsync("/api/auth/forgot-password", new { email = $"nobody@{slug}.test" });
            Assert.Equal(HttpStatusCode.Accepted, known.StatusCode);
            Assert.Equal(HttpStatusCode.Accepted, unknown.StatusCode);
            Assert.Empty(_email.To($"nobody@{slug}.test"));
            Assert.Contains($"/s/{slug}/admin/reset-password?token=", _email.To(ownerEmail).Last().TextBody);

            var token = _email.LinkToken(ownerEmail);
            // A link for this store is useless on another one, and trying doesn't use it up.
            Assert.Equal(HttpStatusCode.BadRequest,
                (await Client("silvano").PostAsJsonAsync("/api/auth/reset-password", new { token, password = "hijacked-password" })).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent,
                (await Client(slug).PostAsJsonAsync("/api/auth/reset-password", new { token, password = "new-owner-password" })).StatusCode);

            Assert.Equal(HttpStatusCode.OK,
                (await Client(slug).PostAsJsonAsync("/api/auth/login", new LoginRequest(ownerEmail, "new-owner-password"))).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized,
                (await Client(slug).PostAsJsonAsync("/api/auth/login", new LoginRequest(ownerEmail, "owner-password-1"))).StatusCode);
        }
    }

    [Collection("Postgres")]
    public class RateLimitTests(PostgresWebApplicationFactory factory)
    {
        [Fact]
        public async Task EmailSendingEndpoints_AreLimitedPerClient()
        {
            var app = factory.WithWebHostBuilder(builder =>
            {
                builder.UseSetting("RateLimiting:EmailSendingPerWindow", "2");
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IEmailSender>();
                    services.AddSingleton<IEmailSender, StoreOnboardingTests.CapturingEmailSender>();
                });
            });
            var client = app.CreateClient();

            var statuses = new List<HttpStatusCode>();
            for (var i = 0; i < 3; i++)
            {
                statuses.Add((await client.PostAsJsonAsync("/api/auth/forgot-password", new { email = "someone@example.com" })).StatusCode);
            }

            Assert.Equal([HttpStatusCode.Accepted, HttpStatusCode.Accepted, HttpStatusCode.TooManyRequests], statuses);
        }
    }
}
