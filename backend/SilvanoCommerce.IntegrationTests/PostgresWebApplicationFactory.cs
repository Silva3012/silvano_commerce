using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SilvanoCommerce.Infrastructure.Persistence;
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

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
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
            await using var db = new SilvanoCommerceDbContext(options);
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
