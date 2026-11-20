using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Customers;
using SilvanoCommerce.Application.Drops;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Application.Products;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests
{
    public class DropServiceTests
    {
        private readonly TestDbContext _db = new(new DbContextOptionsBuilder<TestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

        private static readonly DateTimeOffset Now = new(2026, 11, 18, 10, 0, 0, TimeSpan.Zero);

        private class FixedClock(DateTimeOffset now) : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => now;
        }

        private DropService Sut() => new(_db, new ProductService(_db), new FixedClock(Now));
        private OrderService Orders() => new(_db);

        private Category? _category;

        private async Task<ProductVariant> SeedProductAsync(string name, decimal price, bool active = true)
        {
            _category ??= new Category { Id = Guid.NewGuid(), Name = "Tickets", IsActive = true };
            var product = new Product { Id = Guid.NewGuid(), Name = name, Category = _category, BasePrice = price, IsActive = active };
            var variant = new ProductVariant { Id = Guid.NewGuid(), Product = product, Sku = $"SKU-{Guid.NewGuid():N}", Price = price, IsActive = true };
            _db.AddRange(product, variant, new Inventory { Id = Guid.NewGuid(), ProductVariant = variant, Quantity = 100 });
            await _db.SaveChangesAsync();
            return variant;
        }

        private Task<OrderDto> OrderAsync(string name, string email, bool consent = false, params (ProductVariant Variant, int Quantity)[] items) =>
            Orders().CreateOrderAsync(
                new CreateOrderRequest(name, email, items.Select(i => new CreateOrderItemRequest(i.Variant.Id, i.Quantity)).ToList(), "082 123 4567", consent),
                CancellationToken.None);

        private async Task<DropDto> DropWithAsync(params ProductVariant[] variants)
        {
            var drop = await Sut().CreateAsync(new SaveDropRequest("Summer Sessions", null, null, null));
            await Sut().SetProductsAsync(drop.Id, new SetDropProductsRequest(variants.Select(v => v.ProductId).ToList()));
            return drop;
        }

        [Fact]
        public async Task Create_TrimsAndBlanksFields_TakesAZonelessTimeAsUtc_AndRequiresAName()
        {
            var drop = await Sut().CreateAsync(new SaveDropRequest(
                "  Summer Sessions  ", "   ", new DateTime(2026, 12, 12, 18, 0, 0, DateTimeKind.Unspecified), " The Venue, Cape Town "));

            Assert.Equal("Summer Sessions", drop.Name);
            Assert.Null(drop.Description);
            Assert.Equal("The Venue, Cape Town", drop.Location);
            Assert.Equal(DateTimeKind.Utc, drop.StartsAt!.Value.Kind);
            Assert.Equal(new DateTime(2026, 12, 12, 18, 0, 0, DateTimeKind.Utc), drop.StartsAt);

            await Assert.ThrowsAsync<ValidationException>(() => Sut().CreateAsync(new SaveDropRequest(" ", null, null, null)));
            await Assert.ThrowsAsync<KeyNotFoundException>(() => Sut().UpdateAsync(Guid.NewGuid(), new SaveDropRequest("X", null, null, null)));
        }

        [Fact]
        public async Task ListVisible_ShowsOnlyDropsWithSomethingOnSale_UpcomingSoonestFirst_ThenUndated_ThenPast()
        {
            async Task<DropDto> Drop(string name, DateTime? startsAt, params ProductVariant[] variants)
            {
                var drop = await Sut().CreateAsync(new SaveDropRequest(name, null, startsAt, null));
                await Sut().SetProductsAsync(drop.Id, new SetDropProductsRequest(variants.Select(v => v.ProductId).ToList()));
                return drop;
            }
            var now = Now.UtcDateTime;
            var later = await Drop("Later", now.AddDays(30), await SeedProductAsync("A", 100m));
            var soon = await Drop("Soon", now.AddDays(2), await SeedProductAsync("B", 100m), await SeedProductAsync("C", 50m, active: false));
            var undated = await Drop("Collection", null, await SeedProductAsync("D", 100m));
            var recent = await Drop("Last week", now.AddDays(-7), await SeedProductAsync("E", 100m));
            var old = await Drop("Last year", now.AddDays(-365), await SeedProductAsync("F", 100m));
            await Drop("Empty", now.AddDays(1));
            await Drop("All hidden", now.AddDays(1), await SeedProductAsync("G", 100m, active: false));

            var hiddenCategory = new Category { Id = Guid.NewGuid(), Name = "Hidden", IsActive = false };
            var inHiddenCategory = new Product { Id = Guid.NewGuid(), Name = "H", Category = hiddenCategory, BasePrice = 1m, IsActive = true };
            _db.AddRange(hiddenCategory, inHiddenCategory);
            await _db.SaveChangesAsync();
            var categoryHidden = await Sut().CreateAsync(new SaveDropRequest("Category hidden", null, now.AddDays(1), null));
            await Sut().SetProductsAsync(categoryHidden.Id, new SetDropProductsRequest([inHiddenCategory.Id]));

            var visible = await Sut().ListVisibleAsync();

            Assert.Equal([soon.Id, later.Id, undated.Id, recent.Id, old.Id], visible.Select(d => d.Id));
            Assert.Equal(1, visible.Single(d => d.Id == soon.Id).ProductCount); // the hidden product isn't counted
            Assert.Equal(8, (await Sut().ListAsync()).Count);                   // admins still see every drop
        }

        [Fact]
        public async Task ListVisible_UsesThePhotoOfTheCheapestProductOnSaleThatHasOne()
        {
            var cheapNoPhoto = await SeedProductAsync("GA", 100m);
            var vip = await SeedProductAsync("VIP", 400m);
            var table = await SeedProductAsync("Table", 900m);
            var hiddenWithPhoto = await SeedProductAsync("Early bird", 50m, active: false);
            foreach (var (variant, url) in new[] { (vip, "https://img/vip.jpg"), (table, "https://img/table.jpg"), (hiddenWithPhoto, "https://img/early.jpg") })
            {
                (await _db.Products.SingleAsync(p => p.Id == variant.ProductId)).ImageUrl = url;
            }
            await _db.SaveChangesAsync();
            await DropWithAsync(cheapNoPhoto, vip, table, hiddenWithPhoto);

            Assert.Equal("https://img/vip.jpg", (await Sut().ListVisibleAsync()).Single().ImageUrl);
        }

        [Fact]
        public async Task SetProducts_MakesExactlyThoseTheDropsProducts_MovingOnesFromAnotherDrop()
        {
            var ga = await SeedProductAsync("General Admission", 150m);
            var vip = await SeedProductAsync("VIP", 400m);
            var tee = await SeedProductAsync("T-shirt", 250m);
            var winter = await DropWithAsync(tee);
            var summer = await DropWithAsync(ga, vip);

            await Sut().SetProductsAsync(summer.Id, new SetDropProductsRequest([vip.ProductId, tee.ProductId]));

            var products = await _db.Products.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.DropId);
            Assert.Null(products[ga.ProductId]);              // left out: no longer in the drop
            Assert.Equal(summer.Id, products[vip.ProductId]);
            Assert.Equal(summer.Id, products[tee.ProductId]); // moved from the other drop
            Assert.Equal(0, (await Sut().ListAsync()).Single(d => d.Id == winter.Id).ProductCount);

            await Assert.ThrowsAsync<ValidationException>(() =>
                Sut().SetProductsAsync(summer.Id, new SetDropProductsRequest([Guid.NewGuid()])));
        }

        [Fact]
        public async Task Get_ShowsOnlyVisibleProductsUnlessAskedForAll_AndTheProductPageNamesItsDrop()
        {
            var ga = await SeedProductAsync("General Admission", 150m);
            var hidden = await SeedProductAsync("Early Bird", 100m, active: false);
            var drop = await DropWithAsync(ga, hidden);

            var shown = await Sut().GetAsync(drop.Id);
            Assert.Equal(["General Admission"], shown!.Products.Select(p => p.Name));
            Assert.Equal(2, shown.Drop.ProductCount);
            Assert.Equal(2, (await Sut().GetAsync(drop.Id, includeHidden: true))!.Products.Count);
            Assert.Null(await Sut().GetAsync(Guid.NewGuid()));

            var detail = await new ProductService(_db).GetProductByIdAsync(ga.ProductId);
            Assert.Equal(drop.Id, detail!.Drop!.Id);
            Assert.Equal("Summer Sessions", detail.Drop.Name);
        }

        [Fact]
        public async Task Buyers_AreCompletedOrdersWithTheDropsProducts_SpentCountsOnlyThoseProducts()
        {
            var ga = await SeedProductAsync("General Admission", 150m);
            var other = await SeedProductAsync("Gift card", 500m);
            var drop = await DropWithAsync(ga);

            await OrderAsync("Thandi", "thandi@example.com", true, (ga, 2), (other, 1)); // R300 on the drop, R500 not
            await OrderAsync("Thandi", "thandi@example.com", false, (ga, 1));            // R150
            var cancelled = await OrderAsync("Lerato", "lerato@example.com", true, (ga, 1));
            await Orders().UpdateOrderStatusAsync(cancelled.Id, "Cancelled", CancellationToken.None);
            var unpaid = await OrderAsync("Bongani", "bongani@example.com", true, (ga, 1));
            (await _db.Orders.SingleAsync(o => o.Id == unpaid.Id)).PaymentStatus = PaymentStatus.AwaitingPayment;
            await _db.SaveChangesAsync();
            await OrderAsync("Sipho", "sipho@example.com", false, (other, 1));           // never bought from the drop

            var buyers = await Sut().GetBuyersAsync(drop.Id);

            var thandi = Assert.Single(buyers);
            Assert.Equal("thandi@example.com", thandi.Email);
            Assert.Equal(2, thandi.OrderCount);
            Assert.Equal(450m, thandi.Spent);
            Assert.NotNull(thandi.MarketingConsentAt);
            await Assert.ThrowsAsync<KeyNotFoundException>(() => Sut().GetBuyersAsync(Guid.NewGuid()));
        }

        [Fact]
        public async Task MarketingList_HasOnlyTheDropsBuyersWhoAgreed()
        {
            var ga = await SeedProductAsync("General Admission", 150m);
            var other = await SeedProductAsync("Gift card", 500m);
            var drop = await DropWithAsync(ga);
            await OrderAsync("=Thandi", "thandi@example.com", true, (ga, 1));
            await OrderAsync("Sipho", "sipho@example.com", false, (ga, 1));
            await OrderAsync("Lerato", "lerato@example.com", true, (other, 1)); // agreed, but didn't buy from the drop

            var csv = await Sut().ExportMarketingListAsync(drop.Id);

            var lines = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(MarketingListCsv.Header, lines[0]);
            var row = Assert.Single(lines.Skip(1));
            Assert.StartsWith("\"'=Thandi\",\"thandi@example.com\",", row);
        }

        [Fact]
        public async Task Delete_KeepsTheProductsAndOrders_JustUngrouped()
        {
            var ga = await SeedProductAsync("General Admission", 150m);
            var drop = await DropWithAsync(ga);
            await OrderAsync("Thandi", "thandi@example.com", false, (ga, 1));

            await Sut().DeleteAsync(drop.Id);

            Assert.Empty(await _db.Drops.ToListAsync());
            Assert.Null((await _db.Products.SingleAsync(p => p.Id == ga.ProductId)).DropId);
            Assert.Single(await _db.Orders.ToListAsync());
            await Assert.ThrowsAsync<KeyNotFoundException>(() => Sut().DeleteAsync(drop.Id));
        }
    }
}
