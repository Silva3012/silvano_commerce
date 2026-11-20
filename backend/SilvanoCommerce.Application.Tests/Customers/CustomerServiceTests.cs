using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Customers;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests
{
    public class CustomerServiceTests
    {
        private readonly TestDbContext _db = new(new DbContextOptionsBuilder<TestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

        private CustomerService Sut() => new(_db, new OrderService(_db));
        private OrderService Orders() => new(_db);

        private async Task<ProductVariant> SeedVariantAsync(decimal price = 150m, int stock = 100)
        {
            var category = new Category { Id = Guid.NewGuid(), Name = "Tickets", IsActive = true };
            var product = new Product { Id = Guid.NewGuid(), Name = "General Admission", Category = category, BasePrice = price, IsActive = true };
            var variant = new ProductVariant { Id = Guid.NewGuid(), Product = product, Sku = $"GA-{Guid.NewGuid():N}", Price = price, IsActive = true };
            _db.AddRange(category, product, variant, new Inventory { Id = Guid.NewGuid(), ProductVariant = variant, Quantity = stock });
            await _db.SaveChangesAsync();
            return variant;
        }

        private Task<OrderDto> OrderAsync(ProductVariant variant, string name, string email, int quantity = 1, bool consent = false) =>
            Orders().CreateOrderAsync(new CreateOrderRequest(name, email, [new CreateOrderItemRequest(variant.Id, quantity)], "082 123 4567", consent), CancellationToken.None);

        [Fact]
        public async Task List_TotalsOnlyOrdersThatWentThrough_AndPutsRecentBuyersFirst()
        {
            var variant = await SeedVariantAsync(price: 150m);
            var thandi = await OrderAsync(variant, "Thandi", "thandi@example.com", quantity: 2);  // R300
            await OrderAsync(variant, "Thandi", "thandi@example.com", quantity: 1);                // R150
            var cancelled = await OrderAsync(variant, "Thandi", "thandi@example.com", quantity: 4); // cancelled: not spent
            await Orders().UpdateOrderStatusAsync(cancelled.Id, "Cancelled", CancellationToken.None);
            var awaiting = await _db.Orders.SingleAsync(o => o.Id == thandi.Id);
            awaiting.PaymentStatus = PaymentStatus.AwaitingPayment;  // not paid yet: not spent
            await _db.SaveChangesAsync();
            await OrderAsync(variant, "Sipho", "sipho@example.com");  // the most recent buyer

            var customers = await Sut().ListAsync();

            Assert.Equal(["Sipho", "Thandi"], customers.Select(c => c.Name));
            var t = customers.Single(c => c.Name == "Thandi");
            Assert.Equal(3, t.OrderCount);
            Assert.Equal(150m, t.TotalSpent);
            Assert.False(t.HasAccount);
        }

        [Fact]
        public async Task List_FiltersBySearchAndByMarketingConsent()
        {
            var variant = await SeedVariantAsync();
            await OrderAsync(variant, "Thandi Nkosi", "thandi@example.com", consent: true);
            await OrderAsync(variant, "Sipho Dube", "sipho@example.com");

            Assert.Equal(["Thandi Nkosi"], (await Sut().ListAsync(new CustomerFilter(Search: "NKOSI"))).Select(c => c.Name));
            Assert.Equal(["Sipho Dube"], (await Sut().ListAsync(new CustomerFilter(Search: "sipho@"))).Select(c => c.Name));
            Assert.Equal(["Thandi Nkosi"], (await Sut().ListAsync(new CustomerFilter(MarketingConsentOnly: true))).Select(c => c.Name));
        }

        [Fact]
        public async Task CheckoutConsent_IsKept_WhenALaterOrderLeavesTheBoxUnticked()
        {
            var variant = await SeedVariantAsync();
            await OrderAsync(variant, "Thandi", "thandi@example.com", consent: true);
            var givenAt = (await _db.Customers.SingleAsync()).MarketingConsentAt;
            Assert.NotNull(givenAt);

            await OrderAsync(variant, "Thandi", "THANDI@example.com", consent: false);
            await OrderAsync(variant, "Thandi", "thandi@example.com", consent: true);

            // Still consenting, with the original date.
            Assert.Equal(givenAt, (await _db.Customers.SingleAsync()).MarketingConsentAt);
        }

        [Fact]
        public async Task Get_ReturnsTheCustomerWithTheirOrders_OrNullForSomeoneElse()
        {
            var variant = await SeedVariantAsync();
            await OrderAsync(variant, "Thandi", "thandi@example.com");
            await OrderAsync(variant, "Thandi", "thandi@example.com");
            var id = (await _db.Customers.SingleAsync()).Id;

            var detail = await Sut().GetAsync(id);

            Assert.Equal("Thandi", detail!.Customer.Name);
            Assert.Equal(2, detail.Orders.Count);
            Assert.Null(await Sut().GetAsync(Guid.NewGuid()));
        }

        [Fact]
        public async Task MarketingList_HasOnlyConsentingCustomers()
        {
            var variant = await SeedVariantAsync();
            await OrderAsync(variant, "Thandi", "thandi@example.com", consent: true);
            await OrderAsync(variant, "Sipho", "sipho@example.com");

            var csv = await Sut().ExportMarketingListAsync();

            var lines = csv.TrimEnd().Split("\r\n");
            Assert.Equal("Name,Email,Consent given (UTC)", lines[0]);
            Assert.Equal(2, lines.Length);
            Assert.StartsWith("\"Thandi\",\"thandi@example.com\",\"", lines[1]);
            Assert.DoesNotContain("sipho", csv);
        }

        [Fact]
        public async Task MarketingList_NeutralisesSpreadsheetFormulas_AndEscapesQuotes()
        {
            var variant = await SeedVariantAsync();
            await OrderAsync(variant, "=HYPERLINK(\"http://evil.example\",\"x\")", "a@example.com", consent: true);

            var csv = await Sut().ExportMarketingListAsync();

            Assert.Contains("\"'=HYPERLINK(\"\"http://evil.example\"\",\"\"x\"\")\"", csv);
        }

        [Fact]
        public void WithdrawingConsent_ClearsItAndRecordsWhen_AndGivingItAgainWorks()
        {
            var customer = new Customer();
            var t1 = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
            var t2 = t1.AddDays(1);
            var t3 = t2.AddDays(1);

            customer.GiveMarketingConsent(t1);
            customer.GiveMarketingConsent(t2);
            Assert.Equal(t1, customer.MarketingConsentAt);

            customer.WithdrawMarketingConsent(t2);
            Assert.False(customer.HasMarketingConsent);
            Assert.Equal(t2, customer.MarketingConsentWithdrawnAt);

            customer.GiveMarketingConsent(t3);
            Assert.Equal(t3, customer.MarketingConsentAt);
            Assert.Equal(t2, customer.MarketingConsentWithdrawnAt);
        }
    }
}
