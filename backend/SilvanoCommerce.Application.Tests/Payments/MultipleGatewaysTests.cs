using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Payments;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Payments
{
    /// <summary>A store with two gateways: the shopper's choice, and confirmations that can only pay their own gateway's orders.</summary>
    public class MultipleGatewaysTests
    {
        private readonly PaymentTestKit _kit = new();

        private async Task<ProductVariant> StoreWithBothAsync(int stock = 5)
        {
            var (_, variant) = await _kit.SeedStoreAsync(stock);
            await _kit.ConnectPayFastAsync();
            await _kit.ConnectYocoAsync();
            return variant;
        }

        [Fact]
        public async Task WithoutAChoice_TheStoresFirstGatewayIsUsed()
        {
            var variant = await StoreWithBothAsync();

            var order = await _kit.PlaceOrderAsync(variant);

            Assert.Equal("PayFast", order.Payment!.Provider);
            Assert.Equal(PaymentCheckout.Post, order.Payment.Method);
            Assert.Single(_kit.Gateway.Checkouts);
            Assert.Empty(_kit.CheckoutGateway.Checkouts);
        }

        [Fact]
        public async Task TheShoppersChoice_IsUsed_AndARedirectCheckoutKeepsItsIdOnTheOrder()
        {
            var variant = await StoreWithBothAsync();

            var order = await _kit.PlaceOrderAsync(variant, paymentProvider: "yoco");

            Assert.Equal("Yoco", order.Payment!.Provider);
            Assert.Equal(PaymentCheckout.Redirect, order.Payment.Method);
            Assert.Equal($"https://yoco.test/pay/chk-{order.Id:N}", order.Payment.ActionUrl);
            var request = Assert.Single(_kit.CheckoutGateway.Checkouts);
            Assert.Equal("sk_test_abc", request.Credentials.Get("key"));
            Assert.Equal("https://api.test/api/payment-notifications/yoco", request.Urls.NotifyUrl);
            var saved = await _kit.Db.Orders.AsNoTracking().SingleAsync();
            Assert.Equal("Yoco", saved.PaymentProvider);
            Assert.Equal($"chk-{order.Id:N}", saved.PaymentCheckoutId);
        }

        [Fact]
        public async Task AGatewayTheStoreHasntConnected_IsRefused_BeforeTakingStock()
        {
            var (_, variant) = await _kit.SeedStoreAsync(stock: 5);
            await _kit.ConnectPayFastAsync();

            var ex = await Assert.ThrowsAsync<ValidationException>(() => _kit.PlaceOrderAsync(variant, paymentProvider: "Yoco"));

            Assert.Contains("doesn't take that payment method", ex.Message);
            Assert.Equal(5, await _kit.StockAsync(variant.Id));
            Assert.Empty(await _kit.Db.Orders.ToListAsync());
        }

        [Fact]
        public async Task AChoiceAtAStoreWithoutGateways_IsRefused()
        {
            var (_, variant) = await _kit.SeedStoreAsync();

            await Assert.ThrowsAsync<ValidationException>(() => _kit.PlaceOrderAsync(variant, paymentProvider: "PayFast"));
        }

        [Fact]
        public async Task ACheckoutIdConfirmation_PaysTheOrder_VerifiedWithThatGatewaysSecrets()
        {
            var variant = await StoreWithBothAsync();
            var order = await _kit.PlaceOrderAsync(variant, paymentProvider: "Yoco");

            var outcome = await _kit.Payments().HandleNotificationAsync("yoco", PaymentTestKit.CheckoutNotification($"chk-{order.Id:N}", 1798m));

            Assert.Equal(NotificationOutcome.Paid, outcome);
            var saved = await _kit.Db.Orders.AsNoTracking().SingleAsync();
            Assert.Equal(PaymentStatus.Paid, saved.PaymentStatus);
            Assert.Equal("yoco-123", saved.PaymentReference);
            var verifiedWith = Assert.Single(_kit.CheckoutGateway.VerifiedWith);
            Assert.Equal("whsec-1", verifiedWith.Get("webhookSecret"));
            Assert.Empty(_kit.Gateway.VerifiedWith);
            Assert.Contains(_kit.Outbox.Queued, m => m.To == "thandi@example.com");
        }

        [Fact]
        public async Task OneGatewaysConfirmation_CannotPayAnOrderPlacedThroughAnother()
        {
            var variant = await StoreWithBothAsync();
            var payFastOrder = await _kit.PlaceOrderAsync(variant, paymentProvider: "PayFast");

            // A Yoco notification naming the PayFast order's id, verified with Yoco's secret, must still not pay it.
            var outcome = await _kit.Payments().HandleNotificationAsync("yoco", PaymentTestKit.Notification(payFastOrder.Id, 1798m));

            Assert.Equal(NotificationOutcome.Rejected, outcome);
            Assert.Empty(_kit.CheckoutGateway.VerifiedWith);
            Assert.Equal(PaymentStatus.AwaitingPayment, (await _kit.Db.Orders.AsNoTracking().SingleAsync()).PaymentStatus);
        }

        [Fact]
        public async Task AConfirmationForACheckoutThatIsntOurs_IsIgnored()
        {
            // A Yoco webhook gets every payment on the merchant's account, including ones from elsewhere.
            await StoreWithBothAsync();

            var outcome = await _kit.Payments().HandleNotificationAsync("yoco", PaymentTestKit.CheckoutNotification("chk-from-their-own-site", 50m));

            Assert.Equal(NotificationOutcome.Rejected, outcome);
            Assert.Empty(_kit.CheckoutGateway.VerifiedWith);
        }

        [Fact]
        public async Task AFailedOrExpiredCheckout_LeavesTheOrderWaiting_EvenWithoutAnAmount()
        {
            var variant = await StoreWithBothAsync();
            var order = await _kit.PlaceOrderAsync(variant, paymentProvider: "Yoco");

            var outcome = await _kit.Payments().HandleNotificationAsync("yoco", PaymentTestKit.CheckoutNotification($"chk-{order.Id:N}", 0m, status: "EXPIRED"));

            Assert.Equal(NotificationOutcome.NotCompleted, outcome);
            Assert.Equal(PaymentStatus.AwaitingPayment, (await _kit.Db.Orders.AsNoTracking().SingleAsync()).PaymentStatus);
        }

        [Fact]
        public async Task WhenTheGatewayCantStartThePayment_TheOrderIsReleased_AndTheStockGivenBack()
        {
            var variant = await StoreWithBothAsync(stock: 5);
            _kit.CheckoutGateway.FailCheckouts = true;

            var ex = await Assert.ThrowsAsync<PaymentUnavailableException>(() => _kit.PlaceOrderAsync(variant, quantity: 2, paymentProvider: "Yoco"));

            Assert.Contains("try again", ex.Message);
            Assert.Equal(5, await _kit.StockAsync(variant.Id));
            Assert.Equal(OrderStatus.Cancelled, (await _kit.Db.Orders.AsNoTracking().SingleAsync()).Status);
            Assert.Empty(_kit.Outbox.Queued);
        }
    }
}
