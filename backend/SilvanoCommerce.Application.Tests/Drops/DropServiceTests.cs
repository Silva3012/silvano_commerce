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

        private DropService Sut() => new(_db, new ProductService(_db));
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
                new CreateOrderRequest(name, email, items.Select(i => new CreateOrderItemRequest(i.Variant.Id, i.Quantity)).ToList(), consent),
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
