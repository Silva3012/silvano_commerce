using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Application.Tests.Accounts;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Orders
{
    /// <summary>
    /// Moving an order through fulfilment: which steps fit collection or delivery, what can't be fulfilled, tracking,
    /// the two emails (only on a real change), and the shopper's status page keyed per store.
    /// </summary>
    public class FulfilmentStatusTests
    {
        private class RecordingOutbox : IEmailOutbox
        {
            public List<EmailMessage> Queued { get; } = [];

            public bool TryEnqueue(EmailMessage message)
            {
                Queued.Add(message);
                return true;
            }
        }

        private readonly AccountTestKit _kit = new();
        private readonly RecordingOutbox _outbox = new();
        private readonly AccountTestKit.FakeOrderStatusKeys _keys = new();

        private OrderNotificationService Notifications() => new(
            _kit.Db, _kit.Tenant, _outbox, new AccountTestKit.FakeLinks(), _keys, NullLogger<OrderNotificationService>.Instance);

        private OrderService Orders() => new(_kit.Db, Notifications());

        private OrderTrackingService Tracking() => new(_kit.Db, _kit.Tenant, Orders(), _keys, Notifications());

        private async Task<(Store Store, ProductVariant Variant)> SeedStoreAsync()
        {
            var (store, _) = await _kit.AddStoreWithOwnerAsync();
            var category = new Category { Id = Guid.NewGuid(), Name = "Dresses", IsActive = true };
            var dress = new Product { Id = Guid.NewGuid(), Name = "Linen Wrap Dress", Category = category, CategoryId = category.Id, BasePrice = 899m, IsActive = true };
            var variant = new ProductVariant { Id = Guid.NewGuid(), Product = dress, ProductId = dress.Id, Sku = "LWD-SAN-M", Colour = "Sand", Size = "M", Price = 899m, IsActive = true };
            _kit.Db.AddRange(category, dress, variant, new Inventory { Id = Guid.NewGuid(), ProductVariant = variant, ProductVariantId = variant.Id, Quantity = 5 });
            _kit.Db.StoreSettings.Add(new StoreSettings { Id = Guid.NewGuid(), StoreId = store.Id, StoreName = "Crumb & Co", CollectionDetails = "Melville studio, weekdays 9 to 5" });
            await _kit.Db.SaveChangesAsync();
            return (store, variant);
        }

        private static readonly DeliveryAddressDto Address = new("12 Jacaranda Street", null, "Melville", "Johannesburg", "Gauteng", "2092");

        private async Task<OrderDto> PlaceAsync(ProductVariant variant, string method)
        {
            var order = await Orders().CreateOrderAsync(new CreateOrderRequest(
                "Thandi Mokoena", "thandi@example.com", [new CreateOrderItemRequest(variant.Id, 1)], "082 123 4567",
                Fulfilment: new FulfilmentRequest(method, method == "Delivery" ? Address : null, "Gate code 1234")));
            _outbox.Queued.Clear(); // the order's own emails
            return order;
        }

        [Fact]
        public async Task ADeliveryOrder_GoesShippedWithTracking_AndTheShopperIsEmailedOnce()
        {
            var (store, variant) = await SeedStoreAsync();
            var order = await PlaceAsync(variant, "Delivery");

            var shipped = await Tracking().UpdateFulfilmentAsync(order.Id,
                new UpdateFulfilmentRequest("shipped", "  TCG123456 ", "https://track.courier.example/TCG123456"));

            Assert.Equal("Shipped", shipped.FulfilmentStatus);
            Assert.Equal("TCG123456", shipped.TrackingNumber);
            Assert.NotNull(shipped.FulfilmentUpdatedAt);
            var email = Assert.Single(_outbox.Queued);
            Assert.Equal("thandi@example.com", email.To);
            Assert.Equal($"Your Crumb & Co order {order.Id.ToString()[..8]} is on its way", email.Subject);
            Assert.Contains("Tracking number: TCG123456", email.TextBody);
            Assert.Contains("Delivering to: 12 Jacaranda Street, Melville, Johannesburg, Gauteng 2092", email.TextBody);
            Assert.Contains($"Track your order: https://shop.test/s/{store.Slug}/orders/{order.Id}?key={_keys.Create(store.Id, order.Id)}", email.TextBody);
            // The courier link is clickable in the HTML version.
            Assert.Contains("<a href=\"https://track.courier.example/TCG123456\"", email.HtmlBody);

            // Saving the same step again (e.g. to add tracking) sends nothing new.
            await Tracking().UpdateFulfilmentAsync(order.Id, new UpdateFulfilmentRequest("Shipped", "TCG999"));
            Assert.Single(_outbox.Queued);
        }

        [Fact]
        public async Task ACollectionOrder_GoesReadyForCollection_AndTheEmailSaysWhere()
        {
            var (_, variant) = await SeedStoreAsync();
            var order = await PlaceAsync(variant, "Collection");

            await Tracking().UpdateFulfilmentAsync(order.Id, new UpdateFulfilmentRequest("ReadyForCollection"));

            var email = Assert.Single(_outbox.Queued);
            Assert.EndsWith("is ready to collect", email.Subject);
            Assert.Contains("Collect from: Melville studio, weekdays 9 to 5", email.TextBody);
            Assert.Contains("Your note: Gate code 1234", email.TextBody);
        }

        [Fact]
        public async Task Delivered_AndGoingBack_SendNoEmail_AndGoingBackClearsTracking()
        {
            var (_, variant) = await SeedStoreAsync();
            var order = await PlaceAsync(variant, "Delivery");
            await Tracking().UpdateFulfilmentAsync(order.Id, new UpdateFulfilmentRequest("Shipped", "TCG123456"));
            _outbox.Queued.Clear();

            var delivered = await Tracking().UpdateFulfilmentAsync(order.Id, new UpdateFulfilmentRequest("Delivered"));
            Assert.Equal("Delivered", delivered.FulfilmentStatus);
            Assert.Null(delivered.TrackingNumber);

            var back = await Tracking().UpdateFulfilmentAsync(order.Id, new UpdateFulfilmentRequest("Unfulfilled"));
            Assert.Equal("Unfulfilled", back.FulfilmentStatus);
            Assert.Empty(_outbox.Queued);
        }

        [Theory]
        [InlineData("Collection", "Shipped", "This order is for collection, so it isn't shipped. Mark it ready for collection.")]
        [InlineData("Delivery", "ReadyForCollection", "This order is for delivery, so it isn't collected. Mark it shipped.")]
        [InlineData("Delivery", "Teleported", "'Teleported' is not a fulfilment status.")]
        [InlineData("Delivery", "", "'' is not a fulfilment status.")]
        public async Task AStepThatDoesNotFitTheOrder_IsRefused(string method, string status, string message)
        {
            var (_, variant) = await SeedStoreAsync();
            var order = await PlaceAsync(variant, method);

            var ex = await Assert.ThrowsAsync<ValidationException>(() => Tracking().UpdateFulfilmentAsync(order.Id, new UpdateFulfilmentRequest(status)));

            Assert.Equal(message, ex.Message);
            Assert.Empty(_outbox.Queued);
        }

        [Theory]
        [InlineData("Shipped", null, "http://track.example/1", "The tracking link must be a web address starting with https://.")]
        [InlineData("Shipped", null, "javascript:alert(1)", "The tracking link must be a web address starting with https://.")]
        [InlineData("Shipped", null, "https://user:pass@track.example/1", "The tracking link must be a web address starting with https://.")]
        [InlineData("Delivered", "TCG1", null, "Tracking details are only for shipped orders.")]
        public async Task TrackingDetails_AreChecked(string status, string? number, string? url, string message)
        {
            var (_, variant) = await SeedStoreAsync();
            var order = await PlaceAsync(variant, "Delivery");

            var ex = await Assert.ThrowsAsync<ValidationException>(
                () => Tracking().UpdateFulfilmentAsync(order.Id, new UpdateFulfilmentRequest(status, number, url)));

            Assert.Equal(message, ex.Message);
        }

        [Fact]
        public async Task CancelledOrUnpaidOrders_CannotBeFulfilled()
        {
            var (_, variant) = await SeedStoreAsync();
            var cancelled = await PlaceAsync(variant, "Delivery");
            await Orders().UpdateOrderStatusAsync(cancelled.Id, "Cancelled");
            var unpaid = await PlaceAsync(variant, "Delivery");
            var row = await _kit.Db.Orders.SingleAsync(o => o.Id == unpaid.Id);
            row.PaymentStatus = PaymentStatus.AwaitingPayment;
            await _kit.Db.SaveChangesAsync();

            var a = await Assert.ThrowsAsync<ValidationException>(() => Tracking().UpdateFulfilmentAsync(cancelled.Id, new UpdateFulfilmentRequest("Shipped")));
            var b = await Assert.ThrowsAsync<ValidationException>(() => Tracking().UpdateFulfilmentAsync(unpaid.Id, new UpdateFulfilmentRequest("Shipped")));

            Assert.Contains("cancelled", a.Message);
            Assert.Contains("waiting for payment", b.Message);
        }

        [Fact]
        public async Task AnUnknownOrder_IsNotFound()
        {
            await SeedStoreAsync();

            await Assert.ThrowsAsync<KeyNotFoundException>(() => Tracking().UpdateFulfilmentAsync(Guid.NewGuid(), new UpdateFulfilmentRequest("Delivered")));
        }

        [Fact]
        public async Task TheStatusPage_ShowsTheOrderWithoutTheStreet_ForItsOwnStoreOnly()
        {
            var (store, variant) = await SeedStoreAsync();
            var order = await PlaceAsync(variant, "Delivery");
            await Tracking().UpdateFulfilmentAsync(order.Id, new UpdateFulfilmentRequest("Shipped", "TCG123456"));

            var page = await Tracking().GetForShopperAsync(_keys.Create(store.Id, order.Id));

            Assert.NotNull(page);
            Assert.Equal("Thandi", page.CustomerFirstName);
            Assert.Equal("On its way", page.FulfilmentLabel);
            Assert.Equal("TCG123456", page.TrackingNumber);
            Assert.Equal("Melville, Johannesburg, Gauteng 2092", page.DeliveryArea);
            Assert.Single(page.Items);

            // A key for another store, or for no real order, or a broken one, opens nothing.
            Assert.Null(await Tracking().GetForShopperAsync(_keys.Create(Guid.NewGuid(), order.Id)));
            Assert.Null(await Tracking().GetForShopperAsync(_keys.Create(store.Id, Guid.NewGuid())));
            Assert.Null(await Tracking().GetForShopperAsync("not-a-key"));
            Assert.Null(await Tracking().GetForShopperAsync(null));
        }

        [Fact]
        public async Task ACollectedOrder_ReadsCollected_OnTheStatusPage()
        {
            var (store, variant) = await SeedStoreAsync();
            var order = await PlaceAsync(variant, "Collection");
            await Tracking().UpdateFulfilmentAsync(order.Id, new UpdateFulfilmentRequest("Delivered"));

            var page = await Tracking().GetForShopperAsync(_keys.Create(store.Id, order.Id));

            Assert.Equal("Collected", page!.FulfilmentLabel);
            Assert.Null(page.DeliveryArea);
        }

        [Fact]
        public async Task TheShoppersOwnOrders_CarryTheirStatusKeys()
        {
            var (store, variant) = await SeedStoreAsync();
            var order = await PlaceAsync(variant, "Collection");

            var withKeys = Tracking().WithStatusKeys([order]);

            Assert.Equal(_keys.Create(store.Id, order.Id), Assert.Single(withKeys).StatusKey);
        }
    }
}
