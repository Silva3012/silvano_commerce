using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SilvanoCommerce.Api.Stores;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Stores;
using SilvanoCommerce.Infrastructure.Persistence;
using SilvanoCommerce.Infrastructure.Tenancy;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    /// <summary>The hourly job, run once on demand against real Postgres (and the real store guard).</summary>
    [Collection("Postgres")]
    public class AbandonedSignupCleanupTests(PostgresWebApplicationFactory factory)
    {
        private readonly StoreOnboardingTests.CapturingEmailSender _email = new();

        private WebApplicationFactory<Program> App() => factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(_email);
            }));

        private async Task SignUpAsync(WebApplicationFactory<Program> app, string slug)
        {
            var response = await app.CreateClient().PostAsJsonAsync("/api/stores",
                new StoreSignupRequest("Test Shop", slug, $"owner@{slug}.test", "owner-password-1"));
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        }

        private SilvanoCommerceDbContext Db() => new(
            new DbContextOptionsBuilder<SilvanoCommerceDbContext>().UseNpgsql(factory.ConnectionString).Options,
            new TenantContext());

        [Fact]
        public async Task ExpiredSignups_AreDeletedAndTheirAddressFreed_RecentOnesAreKept()
        {
            var app = App();
            var expired = $"old-{Guid.NewGuid():N}"[..16];
            var recent = $"new-{Guid.NewGuid():N}"[..16];
            await SignUpAsync(app, expired);
            await SignUpAsync(app, recent);

            // Make one signup two days old: its 24-hour verification link has expired.
            await using (var db = Db())
            {
                var store = await db.Stores.SingleAsync(s => s.Slug == expired);
                store.CreatedAt = DateTime.UtcNow.AddDays(-2);
                foreach (var link in await db.OneTimeTokens.Where(t => t.StoreId == store.Id).ToListAsync())
                {
                    link.CreatedAt = store.CreatedAt;
                    link.ExpiresAt = store.CreatedAt.AddHours(24);
                }
                await db.SaveChangesAsync();
            }

            var deleted = await app.Services.GetRequiredService<AbandonedSignupCleanup>().RunOnceAsync();

            Assert.True(deleted >= 1);
            await using (var db = Db())
            {
                Assert.False(await db.Stores.AnyAsync(s => s.Slug == expired));
                Assert.True(await db.Stores.AnyAsync(s => s.Slug == recent));
                Assert.False(await db.Users.IgnoreQueryFilters().AnyAsync(u => u.Email == $"owner@{expired}.test"));
                Assert.True(await db.Users.IgnoreQueryFilters().AnyAsync(u => u.Email == $"owner@{recent}.test"));
            }
            var availability = await app.CreateClient().GetFromJsonAsync<SlugAvailability>($"/api/stores/slug-availability/{expired}");
            Assert.True(availability!.Available);
            // And it can be signed up again.
            await SignUpAsync(app, expired);
        }

        [Fact]
        public async Task OpenStores_AreNeverTouched()
        {
            var app = App();

            await app.Services.GetRequiredService<AbandonedSignupCleanup>().RunOnceAsync();

            Assert.Equal(HttpStatusCode.OK, (await app.CreateClient().GetAsync("/api/stores/silvano")).StatusCode);
        }
    }
}
