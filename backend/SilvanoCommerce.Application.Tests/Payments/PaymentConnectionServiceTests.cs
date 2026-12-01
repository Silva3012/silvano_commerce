using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Payments;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Payments
{
    public class PaymentConnectionServiceTests
    {
        private readonly PaymentTestKit _kit = new();

        [Fact]
        public async Task Connecting_StoresSecretsEncrypted_AndNeverReturnsThem()
        {
            await _kit.Accounts.AddStoreWithOwnerAsync();

            var saved = await _kit.Connections().ConnectAsync("payfast", new Dictionary<string, string?> { ["account"] = " 10012345 ", ["key"] = "abc123key" });

            Assert.True(saved.Connected);
            var connection = Assert.Single(saved.Connections);
            Assert.Equal("PayFast", connection.Provider);
            Assert.Equal("10012345", connection.Settings["account"]);
            Assert.Equal(["key"], connection.SecretsSet);
            Assert.DoesNotContain("abc123key", System.Text.Json.JsonSerializer.Serialize(saved));

            var row = await _kit.Db.StorePaymentConnections.SingleAsync();
            Assert.DoesNotContain("abc123key", row.Secrets);
            Assert.Contains("protected:", row.Secrets);

            var credentials = await _kit.Connections().GetCredentialsAsync("PayFast");
            Assert.Equal("abc123key", credentials!.Get("key"));
            Assert.Equal("10012345", credentials.Get("account"));
        }

        [Fact]
        public async Task EveryGateway_IsListedWithItsFields_ForTheAdminForm()
        {
            await _kit.Accounts.AddStoreWithOwnerAsync();

            var settings = await _kit.Connections().GetAsync();

            Assert.False(settings.Connected);
            Assert.Equal(["PayFast", "Yoco"], settings.Gateways.Select(g => g.Provider));
            Assert.Contains(settings.Gateways[0].Fields, f => f.Name == "key" && f.Secret);
        }

        [Fact]
        public async Task AKeyTheGatewayRefuses_IsReported_AndDoesNotReplaceAWorkingConnection()
        {
            await _kit.Accounts.AddStoreWithOwnerAsync();
            await _kit.ConnectPayFastAsync();

            var ex = await Assert.ThrowsAsync<ValidationException>(() =>
                _kit.Connections().ConnectAsync("PayFast", new Dictionary<string, string?> { ["account"] = "1", ["key"] = "wrong" }));

            Assert.Contains("didn't accept", ex.Message);
            Assert.Equal("a1b2c3d4e5f6g", (await _kit.Connections().GetCredentialsAsync("PayFast"))!.Get("key"));
        }

        [Fact]
        public async Task AnUnknownGateway_IsNotFound()
        {
            await _kit.Accounts.AddStoreWithOwnerAsync();

            await Assert.ThrowsAsync<KeyNotFoundException>(() =>
                _kit.Connections().ConnectAsync("SomePay", new Dictionary<string, string?>()));
        }

        [Fact]
        public async Task AStoreCanConnectSeveralGateways_AndShoppersSeeThemInTheOrderConnected()
        {
            await _kit.Accounts.AddStoreWithOwnerAsync();
            await _kit.ConnectYocoAsync();
            await _kit.ConnectPayFastAsync();

            var methods = await _kit.Connections().GetMethodsAsync();

            Assert.Equal(["Yoco", "PayFast"], methods.Select(m => m.Provider));
            Assert.Equal(2, await _kit.Db.StorePaymentConnections.CountAsync());
            // The webhook is registered at our notification URL for that gateway.
            Assert.Equal("https://api.test/api/payment-notifications/yoco", Assert.Single(_kit.CheckoutGateway.NotifyUrls));
        }

        [Fact]
        public async Task Reconnecting_ReplacesTheConnection_AndRemovesTheOldWebhook()
        {
            await _kit.Accounts.AddStoreWithOwnerAsync();
            await _kit.ConnectYocoAsync();

            await _kit.ConnectYocoAsync();

            var row = await _kit.Db.StorePaymentConnections.SingleAsync();
            Assert.Equal("wh-2", row.WebhookId);
            var (credentials, webhookId) = Assert.Single(_kit.CheckoutGateway.Disconnected);
            Assert.Equal("wh-1", webhookId);
            Assert.Equal("whsec-1", credentials.Get("webhookSecret"));
        }

        [Fact]
        public async Task Disconnecting_RemovesOnlyThatGateway_AndItsWebhook()
        {
            await _kit.Accounts.AddStoreWithOwnerAsync();
            await _kit.ConnectPayFastAsync();
            await _kit.ConnectYocoAsync();

            await _kit.Connections().DisconnectAsync("yoco");

            Assert.Equal(["PayFast"], (await _kit.Connections().GetMethodsAsync()).Select(m => m.Provider));
            Assert.Null(await _kit.Connections().GetCredentialsAsync("Yoco"));
            Assert.Equal("wh-1", Assert.Single(_kit.CheckoutGateway.Disconnected).WebhookId);
        }

        [Fact]
        public async Task DisconnectingTheLastGateway_ReturnsTheStoreToTestOrders()
        {
            await _kit.Accounts.AddStoreWithOwnerAsync();
            await _kit.ConnectPayFastAsync();

            await _kit.Connections().DisconnectAsync("PayFast");

            Assert.False((await _kit.Connections().GetAsync()).Connected);
            Assert.Null(await _kit.Connections().ResolveProviderAsync(null));
        }

        [Fact]
        public async Task AStoreStillOnPayFastsSharedTestMerchant_IsFlagged()
        {
            await _kit.Accounts.AddStoreWithOwnerAsync();
            await _kit.ConnectPayFastAsync();
            // Connected before the shared account was refused (the adapter refuses it now): the admin page warns.
            (await _kit.Db.StorePaymentConnections.SingleAsync()).Settings =
                $$"""{"merchantId":"{{PaymentProviders.PayFastSharedTestMerchantId}}"}""";
            await _kit.Db.SaveChangesAsync();

            Assert.True(Assert.Single((await _kit.Connections().GetAsync()).Connections).UsesTestMerchant);
        }
    }
}
