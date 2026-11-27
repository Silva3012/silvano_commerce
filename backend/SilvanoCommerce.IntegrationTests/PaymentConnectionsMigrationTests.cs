using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SilvanoCommerce.Application.Payments;
using SilvanoCommerce.Infrastructure.Persistence;
using SilvanoCommerce.Infrastructure.Tenancy;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    /// <summary>
    /// The PaymentConnections migration on real Postgres: a store connected to PayFast before it (one row in the old
    /// StorePaymentSettings table, key and passphrase already encrypted) keeps working after it, without decrypting
    /// anything during the migration. Runs in its own fresh database in the shared container.
    /// </summary>
    [Collection("Postgres")]
    public class PaymentConnectionsMigrationTests(PostgresWebApplicationFactory factory)
    {
        private const string MigrationBefore = "20261120132550_AddPhoneAndChannel";

        [Fact]
        public async Task AnExistingPayFastConnection_MovesAcross_AndStillDecrypts()
        {
            var database = $"migration_{Guid.NewGuid():N}";
            await using (var admin = new NpgsqlConnection(factory.ConnectionString))
            {
                await admin.OpenAsync();
                await using var create = new NpgsqlCommand($"CREATE DATABASE \"{database}\"", admin);
                await create.ExecuteNonQueryAsync();
            }
            var connectionString = new NpgsqlConnectionStringBuilder(factory.ConnectionString) { Database = database }.ConnectionString;
            await using var db = new SilvanoCommerceDbContext(
                new DbContextOptionsBuilder<SilvanoCommerceDbContext>().UseNpgsql(connectionString).Options, new TenantContext());
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync(MigrationBefore);

            // Encrypted by the app's own protector, exactly as the old PaymentSettingsService stored them.
            var protector = factory.Services.GetRequiredService<ISecretProtector>();
            var storeId = Guid.NewGuid();
            var rowId = Guid.NewGuid();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "Stores" ("Id", "Slug", "Name", "Status", "CreatedAt") VALUES ({storeId}, 'old-payfast', 'Old PayFast', 'Active', now());
                """);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "StorePaymentSettings" ("Id", "StoreId", "Provider", "MerchantId", "ProtectedMerchantKey", "ProtectedPassphrase", "UpdatedAt")
                VALUES ({rowId}, {storeId}, 'PayFast', '10012345', {protector.Protect("a1b2c3d4e5f6g")}, {protector.Protect("test-passphrase")}, now());
                """);

            await migrator.MigrateAsync();

            db.ChangeTracker.Clear();
            var row = await db.StorePaymentConnections.IgnoreQueryFilters().SingleAsync();
            Assert.Equal(rowId, row.Id);
            Assert.Equal(storeId, row.StoreId);
            Assert.Equal("PayFast", row.Provider);
            Assert.Null(row.WebhookId);
            var settings = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(row.Settings)!;
            var secrets = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(row.Secrets)!;
            Assert.Equal("10012345", settings["merchantId"]);
            Assert.Equal("a1b2c3d4e5f6g", protector.Unprotect(secrets["merchantKey"]));
            Assert.Equal("test-passphrase", protector.Unprotect(secrets["passphrase"]));

            // And back down again: the PayFast row returns to the old table, still decryptable.
            await migrator.MigrateAsync(MigrationBefore);
            var key = await db.Database.SqlQuery<string>($"""SELECT "ProtectedMerchantKey" AS "Value" FROM "StorePaymentSettings" """).SingleAsync();
            Assert.Equal("a1b2c3d4e5f6g", protector.Unprotect(key));
        }

        [Fact]
        public async Task AConnectionWithoutAPassphrase_GetsNoPassphraseSecret()
        {
            var database = $"migration_{Guid.NewGuid():N}";
            await using (var admin = new NpgsqlConnection(factory.ConnectionString))
            {
                await admin.OpenAsync();
                await using var create = new NpgsqlCommand($"CREATE DATABASE \"{database}\"", admin);
                await create.ExecuteNonQueryAsync();
            }
            var connectionString = new NpgsqlConnectionStringBuilder(factory.ConnectionString) { Database = database }.ConnectionString;
            await using var db = new SilvanoCommerceDbContext(
                new DbContextOptionsBuilder<SilvanoCommerceDbContext>().UseNpgsql(connectionString).Options, new TenantContext());
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync(MigrationBefore);
            var protector = factory.Services.GetRequiredService<ISecretProtector>();
            var storeId = Guid.NewGuid();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "Stores" ("Id", "Slug", "Name", "Status", "CreatedAt") VALUES ({storeId}, 'no-phrase', 'No Phrase', 'Active', now());
                """);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "StorePaymentSettings" ("Id", "StoreId", "Provider", "MerchantId", "ProtectedMerchantKey", "ProtectedPassphrase", "UpdatedAt")
                VALUES ({Guid.NewGuid()}, {storeId}, 'PayFast', '10012345', {protector.Protect("a1b2c3d4e5f6g")}, NULL, now());
                """);

            await migrator.MigrateAsync();

            var row = await db.StorePaymentConnections.IgnoreQueryFilters().SingleAsync();
            var secrets = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(row.Secrets)!;
            Assert.Equal(["merchantKey"], secrets.Keys);
        }
    }
}
