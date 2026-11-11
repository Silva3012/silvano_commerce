using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Payments;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Payments
{
    public class PaymentSettingsServiceTests
    {
        private readonly PaymentTestKit _kit = new();

        [Fact]
        public async Task SavingPayFast_StoresTheSecretsEncrypted_AndNeverReturnsThem()
        {
            await _kit.Accounts.AddStoreWithOwnerAsync();

            var saved = await _kit.Settings().SavePayFastAsync(new SavePayFastSettingsRequest(" 10012345 ", "abc123key", "my secret phrase"));

            Assert.True(saved.Connected);
            Assert.Equal("PayFast", saved.Provider);
            Assert.Equal("10012345", saved.MerchantId);
            Assert.True(saved.HasPassphrase);
            Assert.False(saved.UsesTestMerchant);

            var row = await _kit.Db.StorePaymentSettings.SingleAsync();
            Assert.DoesNotContain("abc123key", row.ProtectedMerchantKey);
            Assert.DoesNotContain("my secret phrase", row.ProtectedPassphrase);

            var credentials = await _kit.Settings().GetCredentialsAsync();
            Assert.Equal(new GatewayCredentials("10012345", "abc123key", "my secret phrase"), credentials);
        }

        [Theory]
        [InlineData("", "abc123key")]
        [InlineData("1001-2345", "abc123key")]
        [InlineData("10012345", "")]
        [InlineData("10012345", "abc 123")]
        public async Task SavingPayFast_RejectsMalformedCredentials(string merchantId, string merchantKey)
        {
            await _kit.Accounts.AddStoreWithOwnerAsync();

            await Assert.ThrowsAsync<ValidationException>(() =>
                _kit.Settings().SavePayFastAsync(new SavePayFastSettingsRequest(merchantId, merchantKey, null)));
            Assert.False((await _kit.Settings().GetAsync()).Connected);
        }

        [Fact]
        public async Task TheTestMerchant_ConnectsPayFastsPublicSandboxAccount()
        {
            await _kit.Accounts.AddStoreWithOwnerAsync();

            var saved = await _kit.Settings().UsePayFastTestMerchantAsync();

            Assert.True(saved.UsesTestMerchant);
            Assert.Equal(PaymentSettingsService.PayFastTestMerchant, await _kit.Settings().GetCredentialsAsync());
        }

        [Fact]
        public async Task Disconnecting_ReturnsTheStoreToTestOrders()
        {
            await _kit.Accounts.AddStoreWithOwnerAsync();
            await _kit.Settings().UsePayFastTestMerchantAsync();

            await _kit.Settings().DisconnectAsync();

            Assert.False((await _kit.Settings().GetAsync()).Connected);
            Assert.Null(await _kit.Settings().GetProviderAsync());
            Assert.Null(await _kit.Settings().GetCredentialsAsync());
        }
    }
}
