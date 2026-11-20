using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Logging.Abstractions;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Inventories;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Application.Tests.Accounts;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Orders
{
    public class OrderNotificationTests
    {
        private class RecordingOutbox : IEmailOutbox
        {
            public List<EmailMessage> Queued { get; } = [];
            public bool Full { get; set; }
            public bool Throw { get; set; }

            public bool TryEnqueue(EmailMessage message)
            {
                if (Throw) throw new InvalidOperationException("outbox broke");
                if (Full) return false;
                Queued.Add(message);
                return true;
            }
        }

        private readonly AccountTestKit _kit = new();
        private readonly RecordingOutbox _outbox = new();

        private OrderService Orders() => new(_kit.Db, new OrderNotificationService(
            _kit.Db, _kit.Tenant, _outbox, new AccountTestKit.FakeLinks(), new AccountTestKit.FakeOrderStatusKeys(),
            NullLogger<OrderNotificationService>.Instance));

        /// <summary>An open store (owner owner@crumb.test) with one dress in stock, plus a staff member and a pending invite.</summary>
        private async Task<(Store Store, ProductVariant Variant)> SeedStoreAsync()
        {
            var (store, _) = await _kit.AddStoreWithOwnerAsync();
            _kit.Db.Users.Add(new User { Id = Guid.NewGuid(), StoreId = store.Id, Email = "staff@crumb.test", PasswordHash = "x", Role = UserRole.Staff });
            _kit.Db.Users.Add(new User { Id = Guid.NewGuid(), StoreId = store.Id, Email = "invited@crumb.test", PasswordHash = null, Role = UserRole.Staff });
            var category = new Category { Id = Guid.NewGuid(), Name = "Dresses", IsActive = true };
            var dress = new Product { Id = Guid.NewGuid(), Name = "Linen Wrap Dress", Category = category, CategoryId = category.Id, BasePrice = 899m, IsActive = true };
            var variant = new ProductVariant { Id = Guid.NewGuid(), Product = dress, ProductId = dress.Id, Sku = "LWD-SAN-M", Colour = "Sand", Size = "M", Price = 899m, IsActive = true };
            _kit.Db.Categories.Add(category);
            _kit.Db.Products.Add(dress);
            _kit.Db.ProductVariants.Add(variant);
            _kit.Db.Inventories.Add(new Inventory { Id = Guid.NewGuid(), ProductVariant = variant, ProductVariantId = variant.Id, Quantity = 5 });
            await _kit.Db.SaveChangesAsync();
            return (store, variant);
        }

        private static CreateOrderRequest Order(ProductVariant variant, int quantity = 2) =>
            new("Thandi Shopper", "thandi@example.com", [new CreateOrderItemRequest(variant.Id, quantity)], "082 123 4567");

        [Fact]
        public async Task PlacingAnOrder_QueuesAConfirmationForTheShopper()
        {
            var (_, variant) = await SeedStoreAsync();

            var order = await Orders().CreateOrderAsync(Order(variant));

            var confirmation = Assert.Single(_outbox.Queued, m => m.To == "thandi@example.com");
            Assert.Contains(order.Id.ToString()[..8], confirmation.Subject);
            Assert.Contains("2 × Linen Wrap Dress (Sand / M): R1798.00", confirmation.TextBody);
            Assert.Contains("Total: R1798.00", confirmation.TextBody);
            Assert.Contains("No payment has been taken", confirmation.TextBody);
            // "Track your order" opens this order's status page, with its key, no sign-in needed.
            Assert.Contains($"Track your order: https://shop.test/s/crumb-and-co/orders/{order.Id}?key=", confirmation.TextBody);
        }

        [Fact]
        public async Task PlacingAnOrder_AlertsTheOwnerOnly()
        {
            var (_, variant) = await SeedStoreAsync();

            var order = await Orders().CreateOrderAsync(Order(variant));

            var alert = Assert.Single(_outbox.Queued, m => m.To != "thandi@example.com");
            Assert.Equal("owner@crumb.test", alert.To);
            Assert.Contains("R1798.00", alert.Subject);
            Assert.Contains("Thandi Shopper (thandi@example.com)", alert.TextBody);
            Assert.Contains($"https://shop.test/s/crumb-and-co/admin/orders/{order.Id}", alert.TextBody);
            Assert.Equal(2, _outbox.Queued.Count);
        }

        [Fact]
        public async Task Emails_UseTheStorefrontName_FromStoreSettings()
        {
            var (store, variant) = await SeedStoreAsync();
            _kit.Db.StoreSettings.Add(new StoreSettings { Id = Guid.NewGuid(), StoreId = store.Id, StoreName = "Marula Lane" });
            await _kit.Db.SaveChangesAsync();

            await Orders().CreateOrderAsync(Order(variant));

            Assert.All(_outbox.Queued, m => Assert.Contains("Marula Lane", m.Subject + m.TextBody));
        }

        [Fact]
        public async Task ARejectedOrder_QueuesNothing()
        {
            var (_, variant) = await SeedStoreAsync();

            await Assert.ThrowsAsync<StockConflictException>(() => Orders().CreateOrderAsync(Order(variant, quantity: 50)));

            Assert.Empty(_outbox.Queued);
        }

        [Theory]
        [InlineData(true, false)]
        [InlineData(false, true)]
        public async Task AFullOrBrokenEmailQueue_NeverFailsTheOrder(bool full, bool broken)
        {
            var (_, variant) = await SeedStoreAsync();
            _outbox.Full = full;
            _outbox.Throw = broken;

            var order = await Orders().CreateOrderAsync(Order(variant));

            Assert.Equal("Pending", order.Status);
            Assert.Equal(3, (await _kit.Db.Inventories.FindAsync(_kit.Db.Inventories.Local.Single().Id))!.Quantity);
        }
    }
}
