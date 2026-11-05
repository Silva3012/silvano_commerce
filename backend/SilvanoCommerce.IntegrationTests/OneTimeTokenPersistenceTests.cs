using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SilvanoCommerce.Application.Tokens;
using SilvanoCommerce.Domain.Entities;
using SilvanoCommerce.Infrastructure.Persistence;
using SilvanoCommerce.Infrastructure.Tenancy;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    [Collection("Postgres")]
    public class OneTimeTokenPersistenceTests(PostgresWebApplicationFactory factory)
    {
        private static readonly Guid DefaultStoreId = new("5110a000-0000-4000-8000-000000000001");

        private SilvanoCommerceDbContext NewContext() => new(
            new DbContextOptionsBuilder<SilvanoCommerceDbContext>().UseNpgsql(factory.ConnectionString).Options,
            new TenantContext());

        [Fact]
        public async Task IssueAndRedeem_RoundTripsThroughRealPostgres()
        {
            _ = factory.Server; // make sure the host (and its migrations) is up
            using var scope = factory.Services.CreateScope();
            var tokens = scope.ServiceProvider.GetRequiredService<OneTimeTokenService>();
            var subject = Guid.NewGuid();

            var raw = await tokens.IssueAsync(DefaultStoreId, OneTimeTokenPurpose.AdminPasswordReset, subject, TimeSpan.FromHours(1));

            using var redeemScope = factory.Services.CreateScope();
            var redeemed = await redeemScope.ServiceProvider.GetRequiredService<OneTimeTokenService>()
                .RedeemAsync(OneTimeTokenPurpose.AdminPasswordReset, raw);
            Assert.Equal(new RedeemedToken(DefaultStoreId, subject), redeemed);
        }

        [Fact]
        public async Task ConcurrentRedemption_SecondSaveIsRejectedByTheDatabase()
        {
            _ = factory.Server;
            var tokenId = Guid.NewGuid();
            await using (var setup = NewContext())
            {
                setup.OneTimeTokens.Add(new OneTimeToken
                {
                    Id = tokenId,
                    StoreId = DefaultStoreId,
                    Purpose = OneTimeTokenPurpose.StaffInvite,
                    SubjectId = Guid.NewGuid(),
                    TokenHash = Convert.ToHexStringLower(Guid.NewGuid().ToByteArray()).PadRight(64, '0'),
                    CreatedAt = DateTime.UtcNow,
                    ExpiresAt = DateTime.UtcNow.AddHours(1),
                });
                await setup.SaveChangesAsync();
            }

            // Two requests both read the token while it's still unused...
            await using var first = NewContext();
            await using var second = NewContext();
            var a = await first.OneTimeTokens.SingleAsync(t => t.Id == tokenId);
            var b = await second.OneTimeTokens.SingleAsync(t => t.Id == tokenId);

            // ...only one of them can mark it used.
            a.UsedAt = DateTime.UtcNow;
            await first.SaveChangesAsync();
            b.UsedAt = DateTime.UtcNow;
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
        }
    }
}
