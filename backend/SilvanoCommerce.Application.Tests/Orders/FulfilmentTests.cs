using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Application.Settings;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Orders
{
    /// <summary>Collect or deliver at checkout: the rules, the store's settings, and what the emails say.</summary>
    public class FulfilmentTests
    {
        private static TestDbContext CreateContext() =>
            new(new DbContextOptionsBuilder<TestDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

        private static async Task<ProductVariant> SeedAsync(TestDbContext db, bool offersCollection = true, bool offersDelivery = true)
        {
            var category = new Category { Id = Guid.NewGuid(), Name = "Tops", IsActive = true };
            var product = new Product { Id = Guid.NewGuid(), Name = "Linen Shirt", Category = category, CategoryId = category.Id, BasePrice = 450m, IsActive = true };
            var variant = new ProductVariant { Id = Guid.NewGuid(), Product = product, ProductId = product.Id, Sku = "LS-M", Size = "M", Price = 450m, IsActive = true };
            db.AddRange(category, product, variant, new Inventory { Id = Guid.NewGuid(), ProductVariant = variant, ProductVariantId = variant.Id, Quantity = 5 });
            db.StoreSettings.Add(new StoreSettings { Id = Guid.NewGuid(), StoreName = "Crumb & Co", OffersCollection = offersCollection, OffersDelivery = offersDelivery });
            await db.SaveChangesAsync();
            return variant;
        }

        private static readonly DeliveryAddressDto Address = new("  12 Jacaranda   Street ", "", "Melville", "Johannesburg", "gauteng", "2092");

        private static CreateOrderRequest Order(ProductVariant variant, FulfilmentRequest? fulfilment) =>
            new("Thandi", "thandi@example.com", [new CreateOrderItemRequest(variant.Id, 1)], "082 123 4567", Fulfilment: fulfilment);

        private static async Task<int> StockAsync(TestDbContext db) => (await db.Inventories.AsNoTracking().SingleAsync()).Quantity;

        [Fact]
        public async Task AnOrderWithoutAMethod_IsForCollection_WhenTheStoreOffersIt()
        {
            var db = CreateContext();
            var variant = await SeedAsync(db);

            var order = await new OrderService(db).CreateOrderAsync(Order(variant, null));

            Assert.Equal("Collection", order.Fulfilment!.Method);
            Assert.Null(order.Fulfilment.Address);
            Assert.Equal(FulfilmentMethod.Collection, (await db.Orders.SingleAsync()).FulfilmentMethod);
        }

        [Fact]
        public async Task AnOrderWithoutAMethod_IsRefused_WhenTheStoreOnlyDelivers()
        {
            var db = CreateContext();
            var variant = await SeedAsync(db, offersCollection: false);

            var ex = await Assert.ThrowsAsync<ValidationException>(() => new OrderService(db).CreateOrderAsync(Order(variant, null)));

            Assert.Equal("Choose how to get your order.", ex.Message);
            Assert.Equal(5, await StockAsync(db));
        }

        [Fact]
        public async Task ADeliveryOrder_KeepsTheAddressTidied_AndTheNote()
        {
            var db = CreateContext();
            var variant = await SeedAsync(db);

            var order = await new OrderService(db).CreateOrderAsync(
                Order(variant, new FulfilmentRequest("delivery", Address, "  Pudo locker at   Melville Mall ")));

            Assert.Equal("Delivery", order.Fulfilment!.Method);
            Assert.Equal(new DeliveryAddressDto("12 Jacaranda Street", null, "Melville", "Johannesburg", "Gauteng", "2092"), order.Fulfilment.Address);
            Assert.Equal("Pudo locker at Melville Mall", order.Fulfilment.Note);

            db.ChangeTracker.Clear();
            var saved = await db.Orders.SingleAsync();
            Assert.Equal("Gauteng", saved.DeliveryAddress!.Province);
            Assert.Equal("12 Jacaranda Street", saved.DeliveryAddress.Line1);
        }

        [Theory]
        [InlineData(null, "Melville", "Johannesburg", "Gauteng", "2092", "Enter the street address.")]
        [InlineData("12 Jacaranda Street", "", "Johannesburg", "Gauteng", "2092", "Enter the suburb.")]
        [InlineData("12 Jacaranda Street", "Melville", " ", "Gauteng", "2092", "Enter the city or town.")]
        [InlineData("12 Jacaranda Street", "Melville", "Johannesburg", "Atlantis", "2092", "Choose the province.")]
        [InlineData("12 Jacaranda Street", "Melville", "Johannesburg", "Gauteng", "209", "The postal code must be 4 digits.")]
        [InlineData("12 Jacaranda Street", "Melville", "Johannesburg", "Gauteng", "20921", "The postal code must be 4 digits.")]
        public async Task ADeliveryOrder_NeedsAFullAddress(string? line1, string suburb, string city, string province, string postalCode, string message)
        {
            var db = CreateContext();
            var variant = await SeedAsync(db);
            var address = new DeliveryAddressDto(line1, null, suburb, city, province, postalCode);

            var ex = await Assert.ThrowsAsync<ValidationException>(
                () => new OrderService(db).CreateOrderAsync(Order(variant, new FulfilmentRequest("Delivery", address))));

            Assert.Equal(message, ex.Message);
            Assert.Equal(5, await StockAsync(db));
            Assert.Empty(await db.Orders.ToListAsync());
        }

        [Fact]
        public async Task ADeliveryOrderWithNoAddress_IsRefused()
        {
            var db = CreateContext();
            var variant = await SeedAsync(db);

            var ex = await Assert.ThrowsAsync<ValidationException>(
                () => new OrderService(db).CreateOrderAsync(Order(variant, new FulfilmentRequest("Delivery"))));

            Assert.Equal("Enter the delivery address.", ex.Message);
        }

        [Fact]
        public async Task ACollectionOrder_IgnoresAnyAddressSent()
        {
            var db = CreateContext();
            var variant = await SeedAsync(db);

            var order = await new OrderService(db).CreateOrderAsync(Order(variant, new FulfilmentRequest("Collection", Address, "After 5pm")));

            Assert.Null(order.Fulfilment!.Address);
            Assert.Equal("After 5pm", order.Fulfilment.Note);
            Assert.Null((await db.Orders.SingleAsync()).DeliveryAddress);
        }

        [Theory]
        [InlineData(true, false, "Delivery", "This store doesn't deliver. Choose collection.")]
        [InlineData(false, true, "Collection", "This store doesn't offer collection. Choose delivery.")]
        [InlineData(true, true, "Teleport", "'Teleport' is not a way to get an order. Choose collection or delivery.")]
        [InlineData(true, true, "7", "'7' is not a way to get an order. Choose collection or delivery.")]
        public async Task AMethodTheStoreDoesNotOffer_IsRefused(bool collection, bool delivery, string method, string message)
        {
            var db = CreateContext();
            var variant = await SeedAsync(db, collection, delivery);

            var ex = await Assert.ThrowsAsync<ValidationException>(
                () => new OrderService(db).CreateOrderAsync(Order(variant, new FulfilmentRequest(method, Address))));

            Assert.Equal(message, ex.Message);
            Assert.Equal(5, await StockAsync(db));
        }

        [Fact]
        public async Task ANoteThatIsTooLong_IsRefused()
        {
            var db = CreateContext();
            var variant = await SeedAsync(db);

            await Assert.ThrowsAsync<ValidationException>(() => new OrderService(db).CreateOrderAsync(
                Order(variant, new FulfilmentRequest("Collection", Note: new string('x', FulfilmentRules.MaxNoteLength + 1)))));
        }

        [Fact]
        public async Task Settings_OfferBothByDefault_AndSaveWithoutTouchingTheRest()
        {
            var db = CreateContext();
            var service = new StoreSettingsService(db);
            Assert.Equal(StoreFulfilmentSettings.Default, (await service.GetAsync()).Fulfilment);
            await service.UpdateContactAsync(StoreContactDetails.Empty with { Email = "hello@crumb.co.za" });

            var saved = await service.UpdateFulfilmentAsync(new StoreFulfilmentSettings(false, true, "  ", "  We deliver in Gauteng.\r\nWe'll WhatsApp you. "));

            Assert.Equal(new StoreFulfilmentSettings(false, true, null, "We deliver in Gauteng.\nWe'll WhatsApp you."), saved.Fulfilment);
            Assert.Equal("hello@crumb.co.za", saved.Contact.Email);
            Assert.Equal(saved.Fulfilment, (await service.GetAsync()).Fulfilment);
        }

        [Fact]
        public async Task Settings_MustOfferAtLeastOneWay()
        {
            var service = new StoreSettingsService(CreateContext());

            var ex = await Assert.ThrowsAsync<ValidationException>(() => service.UpdateFulfilmentAsync(new StoreFulfilmentSettings(false, false, null, null)));

            Assert.Contains("at least one", ex.Message);
        }

        [Fact]
        public async Task Settings_DetailsAreLimitedInLength()
        {
            var service = new StoreSettingsService(CreateContext());

            await Assert.ThrowsAsync<ValidationException>(() => service.UpdateFulfilmentAsync(
                new StoreFulfilmentSettings(true, true, new string('x', StoreFulfilmentSettings.MaxDetailsLength + 1), null)));
        }

        private static OrderDto PlacedOrder(OrderFulfilmentDto? fulfilment) => new(
            Guid.NewGuid(), Guid.NewGuid(), "Thandi", "thandi@example.com", "Pending", 450m, DateTime.UtcNow,
            [new OrderItemDto(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Linen Shirt", "M", 1, 450m, 450m)],
            Fulfilment: fulfilment);

        [Fact]
        public void Emails_GiveTheDeliveryAddressAndNote_ToTheShopperAndTheOwner()
        {
            var order = PlacedOrder(new OrderFulfilmentDto("Delivery",
                new DeliveryAddressDto("12 Jacaranda Street", "Unit 4", "Melville", "Johannesburg", "Gauteng", "2092"), "Gate code <1234>"));

            var confirmation = OrderEmails.Confirmation(order, "Crumb & Co", "https://shop.test/account");
            var alert = OrderEmails.NewOrderAlert(order, "owner@crumb.test", "Crumb & Co", "https://shop.test/admin");

            const string line = "Delivery to: 12 Jacaranda Street, Unit 4, Melville, Johannesburg, Gauteng 2092";
            Assert.Contains(line, confirmation.TextBody);
            Assert.Contains("Crumb & Co will arrange delivery and be in touch about when it arrives.", confirmation.TextBody);
            Assert.Contains("Your note: Gate code <1234>", confirmation.TextBody);
            Assert.Contains(line, alert.TextBody);
            Assert.Contains("You arrange this delivery: no delivery fee was added to the order.", alert.TextBody);
            Assert.Contains("Note from the shopper: Gate code <1234>", alert.TextBody);
            // The shopper typed the note: in HTML it is text, never markup.
            Assert.Contains("Gate code &lt;1234&gt;", alert.HtmlBody);
            Assert.DoesNotContain("<1234>", alert.HtmlBody);
        }

        [Fact]
        public void Emails_TellTheShopperWhereToCollect()
        {
            var order = PlacedOrder(new OrderFulfilmentDto("Collection", null, null));

            var withDetails = OrderEmails.Confirmation(order, "Crumb & Co", "https://shop.test/account", "Sandton studio,\nweekdays 9 to 5");
            var withoutDetails = OrderEmails.Confirmation(order, "Crumb & Co", "https://shop.test/account");
            var alert = OrderEmails.NewOrderAlert(order, "owner@crumb.test", "Crumb & Co", "https://shop.test/admin");

            Assert.Contains("Collection: Sandton studio, weekdays 9 to 5", withDetails.TextBody);
            Assert.Contains("Collection: Crumb & Co will let you know where and when to collect.", withoutDetails.TextBody);
            Assert.Contains("Collection: the shopper will collect this order.", alert.TextBody);
            Assert.DoesNotContain("note", alert.TextBody, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void Emails_ForOrdersFromBeforeTheChoice_SayNothingAboutIt()
        {
            var confirmation = OrderEmails.Confirmation(PlacedOrder(null), "Crumb & Co", "https://shop.test/account");

            Assert.DoesNotContain("Collection", confirmation.TextBody);
            Assert.DoesNotContain("Delivery to", confirmation.TextBody);
        }
    }
}
