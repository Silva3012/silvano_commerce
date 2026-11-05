using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SilvanoCommerce.Infrastructure.Persistence;
using SilvanoCommerce.Infrastructure.Tenancy;
using Testcontainers.PostgreSql;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    /// <summary>
    /// Boots the real API against a throwaway Postgres container - no dependency on the
    /// dev docker-compose database's state, and no manual "docker compose up" precondition.
    /// Shared across the whole integration suite via the "Postgres" collection so the
    /// container only starts once per test run.
    /// </summary>
    public class PostgresWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
    {
        private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16").Build();

        /// <summary>The store the AddStores migration creates and dev seeding fills.</summary>
        public const string DefaultStoreSlug = "silvano";

        /// <summary>Every store-scoped API call must name its store; tests target the default one unless they say otherwise.</summary>
        protected override void ConfigureClient(HttpClient client)
        {
            base.ConfigureClient(client);
            client.DefaultRequestHeaders.Add("X-Store", DefaultStoreSlug);
        }

        public string ConnectionString => _postgres.GetConnectionString();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            // Every test client shares one IP, so the per-IP email limit would trip across tests.
            // RateLimitTests lowers it again to check the limit itself.
            builder.UseSetting("RateLimiting:EmailSendingPerWindow", "1000");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Default"] = _postgres.GetConnectionString(),
                });
            });
        }

        async Task IAsyncLifetime.InitializeAsync()
        {
            await _postgres.StartAsync();

            // Migrate before the host ever starts - Program.cs seeds data on startup
            // (IsDevelopment()), which assumes the schema already exists.
            var options = new DbContextOptionsBuilder<SilvanoCommerceDbContext>()
                .UseNpgsql(_postgres.GetConnectionString())
                .Options;
            await using var db = new SilvanoCommerceDbContext(options, new TenantContext());
            await db.Database.MigrateAsync();
        }

        async Task IAsyncLifetime.DisposeAsync()
        {
            await _postgres.DisposeAsync();
        }
    }

    [CollectionDefinition("Postgres")]
    public class PostgresCollection : ICollectionFixture<PostgresWebApplicationFactory>;
}
