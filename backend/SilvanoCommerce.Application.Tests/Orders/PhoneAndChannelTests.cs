using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Orders
{
    /// <summary>The phone every order needs (stored in one international form) and the channel a shared link carried.</summary>
    public class PhoneAndChannelTests
    {
        [Theory]
        [InlineData("082 123 4567", "+27821234567")]
        [InlineData("0821234567", "+27821234567")]
        [InlineData("082-123-4567", "+27821234567")]
        [InlineData("(082) 123 4567", "+27821234567")]
        [InlineData("27821234567", "+27821234567")]
        [InlineData("+27 82 123 4567", "+27821234567")]
        [InlineData("+27 082 123 4567", "+27821234567")]
        [InlineData("  +44 20 7946 0958 ", "+442079460958")]
        public void PhoneNumbers_BecomeOneInternationalForm(string input, string expected) =>
            Assert.Equal(expected, PhoneNumbers.Normalise(input));

        [Theory]
        [InlineData("082 123 456")] // too short
        [InlineData("082 123 45678")] // too long for a local number
        [InlineData("0021234567")] // international prefix written as local
        [InlineData("call me")]
        [InlineData("082 123 4567 ext 2")]
        [InlineData("+27 82 +123 4567")]
        [InlineData("+1234567")] // 7 digits
        [InlineData("+1234567890123456")] // 16 digits
        [InlineData("2782123456")] // 27 but too short
        public void BadPhoneNumbers_AreRefused(string input)
        {
            var ex = Assert.Throws<ValidationException>(() => PhoneNumbers.Normalise(input));
            Assert.Equal(PhoneNumbers.Invalid, ex.Message);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void AMissingPhoneNumber_IsRefused(string? input)
        {
            var ex = Assert.Throws<ValidationException>(() => PhoneNumbers.Normalise(input));
            Assert.Contains("phone number", ex.Message);
        }

        [Fact]
        public void PhoneNumbers_ReadTheLocalWay()
        {
            Assert.Equal("+27 82 123 4567", PhoneNumbers.Display("+27821234567"));
            Assert.Equal("+442079460958", PhoneNumbers.Display("+442079460958"));
        }

        [Theory]
        [InlineData(null, SalesChannel.Web)]
        [InlineData("", SalesChannel.Web)]
        [InlineData("whatsapp", SalesChannel.WhatsApp)]
        [InlineData("WhatsApp", SalesChannel.WhatsApp)]
        [InlineData(" INSTAGRAM ", SalesChannel.Instagram)]
        [InlineData("tiktok", SalesChannel.TikTok)]
        [InlineData("web", SalesChannel.Web)]
        [InlineData("newsletter", SalesChannel.Other)]
        [InlineData("2", SalesChannel.Other)] // an enum number is not a tag
        public void ChannelTags_MapToChannels(string? tag, SalesChannel expected) =>
            Assert.Equal(expected, SalesChannels.FromTag(tag));

        private static TestDbContext CreateContext() =>
            new(new DbContextOptionsBuilder<TestDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

        private static async Task<ProductVariant> SeedAsync(TestDbContext db)
        {
            var category = new Category { Id = Guid.NewGuid(), Name = "Tops", IsActive = true };
            var product = new Product { Id = Guid.NewGuid(), Name = "Linen Shirt", Category = category, CategoryId = category.Id, BasePrice = 450m, IsActive = true };
            var variant = new ProductVariant { Id = Guid.NewGuid(), Product = product, ProductId = product.Id, Sku = "LS-M", Size = "M", Price = 450m, IsActive = true };
            db.AddRange(category, product, variant, new Inventory { Id = Guid.NewGuid(), ProductVariant = variant, ProductVariantId = variant.Id, Quantity = 10 });
            await db.SaveChangesAsync();
            return variant;
        }

        private static CreateOrderRequest Order(ProductVariant variant, string? phone, string? channel = null) =>
            new("Thandi", "thandi@example.com", [new CreateOrderItemRequest(variant.Id, 1)], phone, Channel: channel);

        [Fact]
        public async Task AnOrder_KeepsItsPhoneAndChannel_AndTheCustomerKeepsTheLatestNumber()
        {
            var db = CreateContext();
            var variant = await SeedAsync(db);
            var orders = new OrderService(db);

            var first = await orders.CreateOrderAsync(Order(variant, "082 123 4567", "instagram"));
            var second = await orders.CreateOrderAsync(Order(variant, "+27 71 555 0000"));

            Assert.Equal("+27821234567", first.CustomerPhone);
            Assert.Equal("Instagram", first.Channel);
            Assert.Equal("Web", second.Channel);
            db.ChangeTracker.Clear();
            Assert.Equal("+27715550000", (await db.Customers.SingleAsync()).Phone);
            // The first order still shows the number given with it.
            Assert.Equal("+27821234567", (await orders.GetOrderByIdAsync(first.Id))!.CustomerPhone);
        }

        [Fact]
        public async Task AnOrderWithoutAPhone_IsRefused_BeforeTakingStock()
        {
            var db = CreateContext();
            var variant = await SeedAsync(db);

            await Assert.ThrowsAsync<ValidationException>(() => new OrderService(db).CreateOrderAsync(Order(variant, null)));
            await Assert.ThrowsAsync<ValidationException>(() => new OrderService(db).CreateOrderAsync(Order(variant, "not a number")));

            Assert.Equal(10, (await db.Inventories.AsNoTracking().SingleAsync()).Quantity);
            Assert.Empty(await db.Orders.ToListAsync());
            Assert.Empty(await db.Customers.ToListAsync());
        }

        [Fact]
        public async Task TheSalesSummary_SplitsCompletedSalesByChannel()
        {
            var db = CreateContext();
            var variant = await SeedAsync(db);
            var orders = new OrderService(db);
            await orders.CreateOrderAsync(Order(variant, "0821234567", "whatsapp"));
            await orders.CreateOrderAsync(Order(variant, "0821234567", "whatsapp"));
            var cancelled = await orders.CreateOrderAsync(Order(variant, "0821234567", "whatsapp"));
            await orders.UpdateOrderStatusAsync(cancelled.Id, "Cancelled");
            var unpaid = await orders.CreateOrderAsync(Order(variant, "0821234567", "tiktok"));
            (await db.Orders.SingleAsync(o => o.Id == unpaid.Id)).PaymentStatus = PaymentStatus.AwaitingPayment;
            await db.SaveChangesAsync();
            await orders.CreateOrderAsync(Order(variant, "0821234567"));

            var summary = await orders.GetSalesSummaryAsync();

            Assert.Equal(5, summary.TotalOrders);
            Assert.Equal(1350m, summary.TotalRevenue); // 2 WhatsApp + 1 Web; cancelled and unpaid left out
            Assert.Equal(2, summary.OrdersByChannel["WhatsApp"]);
            Assert.Equal(900m, summary.RevenueByChannel["WhatsApp"]);
            Assert.Equal(0, summary.OrdersByChannel["TikTok"]);
            Assert.Equal(1, summary.OrdersByChannel["Web"]);
            Assert.Equal(Enum.GetNames<SalesChannel>(), summary.OrdersByChannel.Keys.ToArray());
        }

        [Fact]
        public void TheOwnersAlert_GivesThePhoneNumber()
        {
            var order = new OrderDto(Guid.NewGuid(), Guid.NewGuid(), "Thandi", "thandi@example.com", "Pending", 450m, DateTime.UtcNow,
                [new OrderItemDto(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Linen Shirt", "M", 1, 450m, 450m)],
                CustomerPhone: "+27821234567");

            var alert = OrderEmails.NewOrderAlert(order, "owner@crumb.test", "Crumb & Co", "https://shop.test/admin");

            Assert.Contains("Phone: +27 82 123 4567", alert.TextBody);
        }
    }
}
