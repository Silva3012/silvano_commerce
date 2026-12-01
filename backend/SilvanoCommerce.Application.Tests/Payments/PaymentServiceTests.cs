using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Payments;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Payments
{
    public class PaymentServiceTests
    {
        private readonly PaymentTestKit _kit = new();

        private async Task<ProductVariant> StoreWithPayFastAsync(int stock = 5)
        {
            var (_, variant) = await _kit.SeedStoreAsync(stock);
            await _kit.ConnectPayFastAsync();
            return variant;
        }

        [Fact]
        public async Task AStoreWithoutAGateway_StillTakesTestOrders_WithEmailsAtOnce()
        {
            var (_, variant) = await _kit.SeedStoreAsync();

            var order = await _kit.PlaceOrderAsync(variant);

            Assert.Equal("NotRequired", order.PaymentStatus);
            Assert.Null(order.Payment);
            Assert.Empty(_kit.Gateway.Checkouts);
            Assert.Contains(_kit.Outbox.Queued, m => m.To == "thandi@example.com" && m.TextBody.Contains("No payment has been taken"));
        }

        [Fact]
        public async Task AStoreWithPayFast_SendsTheShopperToPay_ReservingStock_AndHoldingTheEmails()
        {
            var variant = await StoreWithPayFastAsync(stock: 5);

            var order = await _kit.PlaceOrderAsync(variant, quantity: 2);

            Assert.Equal("AwaitingPayment", order.PaymentStatus);
            Assert.NotNull(order.Payment);
            Assert.Equal("https://gateway.test/pay", order.Payment!.ActionUrl);
            var request = Assert.Single(_kit.Gateway.Checkouts);
            Assert.Equal(order.Id, request.OrderId);
            Assert.Equal(1798m, request.Amount);
            PaymentTestKit.AssertCredentials(PaymentTestKit.SandboxAccount, request.Credentials);
            Assert.Equal($"https://shop.test/s/crumb-and-co/checkout/complete?order={order.Id}", request.Urls.ReturnUrl);
            Assert.Equal($"https://shop.test/s/crumb-and-co/checkout/cancelled?order={order.Id}", request.Urls.CancelUrl);
            Assert.Equal("https://api.test/api/payment-notifications/payfast", request.Urls.NotifyUrl);
            Assert.Equal(3, await _kit.StockAsync(variant.Id));
            Assert.Empty(_kit.Outbox.Queued);
        }

        [Fact]
        public async Task AVerifiedPayment_MarksTheOrderPaid_AndSendsTheEmails()
        {
            var variant = await StoreWithPayFastAsync();
            var order = await _kit.PlaceOrderAsync(variant);

            var outcome = await _kit.Payments().HandleNotificationAsync("payfast", PaymentTestKit.Notification(order.Id, 1798m));

            Assert.Equal(NotificationOutcome.Paid, outcome);
            var saved = await _kit.Db.Orders.AsNoTracking().SingleAsync(o => o.Id == order.Id);
            Assert.Equal(PaymentStatus.Paid, saved.PaymentStatus);
            Assert.Equal("payfast-123", saved.PaymentReference);
            Assert.NotNull(saved.PaidAt);
            PaymentTestKit.AssertCredentials(PaymentTestKit.SandboxAccount, Assert.Single(_kit.Gateway.VerifiedWith));
            var confirmation = Assert.Single(_kit.Outbox.Queued, m => m.To == "thandi@example.com");
            Assert.Contains("Paid with PayFast", confirmation.TextBody);
            Assert.Contains("sandbox test payment", confirmation.TextBody);
            Assert.Contains(_kit.Outbox.Queued, m => m.To == "owner@crumb.test");
        }

        [Fact]
        public async Task ARepeatedNotification_ChangesNothing_AndDoesNotEmailTwice()
        {
            var variant = await StoreWithPayFastAsync();
            var order = await _kit.PlaceOrderAsync(variant);
            await _kit.Payments().HandleNotificationAsync("payfast", PaymentTestKit.Notification(order.Id, 1798m));
            var emails = _kit.Outbox.Queued.Count;

            var outcome = await _kit.Payments().HandleNotificationAsync("payfast", PaymentTestKit.Notification(order.Id, 1798m));

            Assert.Equal(NotificationOutcome.AlreadyPaid, outcome);
            Assert.Equal(emails, _kit.Outbox.Queued.Count);
        }

        [Fact]
        public async Task APaymentForTheWrongAmount_IsRejected()
        {
            var variant = await StoreWithPayFastAsync();
            var order = await _kit.PlaceOrderAsync(variant);

            var outcome = await _kit.Payments().HandleNotificationAsync("payfast", PaymentTestKit.Notification(order.Id, 1.00m));

            Assert.Equal(NotificationOutcome.Rejected, outcome);
            Assert.Equal(PaymentStatus.AwaitingPayment, (await _kit.Db.Orders.AsNoTracking().SingleAsync()).PaymentStatus);
            Assert.Empty(_kit.Outbox.Queued);
        }

        [Fact]
        public async Task AnUnverifiedNotification_IsRejected()
        {
            var variant = await StoreWithPayFastAsync();
            var order = await _kit.PlaceOrderAsync(variant);

            var outcome = await _kit.Payments().HandleNotificationAsync("payfast", PaymentTestKit.Notification(order.Id, 1798m, valid: false));

            Assert.Equal(NotificationOutcome.Rejected, outcome);
            Assert.Equal(PaymentStatus.AwaitingPayment, (await _kit.Db.Orders.AsNoTracking().SingleAsync()).PaymentStatus);
        }

        [Fact]
        public async Task ANotificationForAnUnknownOrder_IsRejected_WithoutVerifying()
        {
            await StoreWithPayFastAsync();

            var outcome = await _kit.Payments().HandleNotificationAsync("payfast", PaymentTestKit.Notification(Guid.NewGuid(), 1798m));

            Assert.Equal(NotificationOutcome.Rejected, outcome);
            Assert.Empty(_kit.Gateway.VerifiedWith);
        }

        [Fact]
        public async Task ANotificationForAStoreThatDisconnectedItsGateway_IsRejected()
        {
            var variant = await StoreWithPayFastAsync();
            var order = await _kit.PlaceOrderAsync(variant);
            await _kit.Connections().DisconnectAsync("PayFast");

            var outcome = await _kit.Payments().HandleNotificationAsync("payfast", PaymentTestKit.Notification(order.Id, 1798m));

            Assert.Equal(NotificationOutcome.Rejected, outcome);
        }

        [Fact]
        public async Task AFailedPayment_LeavesTheOrderWaiting()
        {
            var variant = await StoreWithPayFastAsync();
            var order = await _kit.PlaceOrderAsync(variant);

            var outcome = await _kit.Payments().HandleNotificationAsync("payfast", PaymentTestKit.Notification(order.Id, 1798m, status: "FAILED"));

            Assert.Equal(NotificationOutcome.NotCompleted, outcome);
            Assert.Equal(PaymentStatus.AwaitingPayment, (await _kit.Db.Orders.AsNoTracking().SingleAsync()).PaymentStatus);
        }

        [Fact]
        public async Task ReleasingAnUnpaidOrder_CancelsIt_AndGivesTheStockBack()
        {
            var variant = await StoreWithPayFastAsync(stock: 5);
            var order = await _kit.PlaceOrderAsync(variant, quantity: 2);

            Assert.True(await _kit.Payments().ReleaseUnpaidAsync(order.Id));

            Assert.Equal(5, await _kit.StockAsync(variant.Id));
            var payment = await _kit.Payments().GetOrderPaymentAsync(order.Id);
            Assert.Equal(new OrderPaymentDto(order.Id, "AwaitingPayment", "Cancelled"), payment);
            Assert.False(await _kit.Payments().ReleaseUnpaidAsync(order.Id));
            Assert.Equal(5, await _kit.StockAsync(variant.Id));
        }

        [Fact]
        public async Task ReleasingAPaidOrder_OrATestOrder_DoesNothing()
        {
            var variant = await StoreWithPayFastAsync(stock: 5);
            var paid = await _kit.PlaceOrderAsync(variant, quantity: 1);
            await _kit.Payments().HandleNotificationAsync("payfast", PaymentTestKit.Notification(paid.Id, 899m));
            await _kit.Connections().DisconnectAsync("PayFast");
            var testOrder = await _kit.PlaceOrderAsync(variant, quantity: 1);

            Assert.False(await _kit.Payments().ReleaseUnpaidAsync(paid.Id));
            Assert.False(await _kit.Payments().ReleaseUnpaidAsync(testOrder.Id));
            Assert.Equal(3, await _kit.StockAsync(variant.Id));
        }

        [Fact]
        public async Task APaymentAfterTheOrderWasReleased_IsRecorded_ButNotReReserved()
        {
            var variant = await StoreWithPayFastAsync(stock: 5);
            var order = await _kit.PlaceOrderAsync(variant, quantity: 2);
            await _kit.Payments().ReleaseUnpaidAsync(order.Id);

            var outcome = await _kit.Payments().HandleNotificationAsync("payfast", PaymentTestKit.Notification(order.Id, 1798m));

            Assert.Equal(NotificationOutcome.PaidAfterCancellation, outcome);
            Assert.Equal(new OrderPaymentDto(order.Id, "Paid", "Cancelled"), await _kit.Payments().GetOrderPaymentAsync(order.Id));
            Assert.Equal(5, await _kit.StockAsync(variant.Id));
            Assert.Empty(_kit.Outbox.Queued);
        }

        [Fact]
        public async Task OnlyOrdersStillUnpaidAfterTheWindow_Expire()
        {
            var variant = await StoreWithPayFastAsync(stock: 10);
            var old = await _kit.PlaceOrderAsync(variant, quantity: 1);
            var recent = await _kit.PlaceOrderAsync(variant, quantity: 1);
            var oldPaid = await _kit.PlaceOrderAsync(variant, quantity: 1);
            await _kit.Payments().HandleNotificationAsync("payfast", PaymentTestKit.Notification(oldPaid.Id, 899m));
            foreach (var id in new[] { old.Id, oldPaid.Id })
            {
                var row = await _kit.Db.Orders.SingleAsync(o => o.Id == id);
                row.CreatedAt = DateTime.UtcNow.AddHours(-2);
            }
            await _kit.Db.SaveChangesAsync();

            var expired = await _kit.Payments().FindExpiredUnpaidAsync(TimeSpan.FromMinutes(60));

            var (orderId, _) = Assert.Single(expired);
            Assert.Equal(old.Id, orderId);
            Assert.DoesNotContain(expired, e => e.OrderId == recent.Id);
        }
    }
}
