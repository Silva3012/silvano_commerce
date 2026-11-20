using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Inventories;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Orders
{
    public class OrderServiceTests
    {
        private static IAppDbContext CreateContext(string dbName)
        {
            var options = new DbContextOptionsBuilder<TestDbContext>()
                .UseInMemoryDatabase(databaseName: dbName)
                .Options;

            return new TestDbContext(options);
        }

        private static (Category Category, Product Product, ProductVariant Variant, Inventory Inventory) SeedProductWithVariant(
            IAppDbContext dbContext, int stockQuantity, decimal price = 1200m)
        {
            var category = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };
            var product = new Product { Id = Guid.NewGuid(), Name = "Straight Bundle", Category = category, CategoryId = category.Id, BasePrice = price, IsActive = true };
            var variant = new ProductVariant { Id = Guid.NewGuid(), Product = product, ProductId = product.Id, Sku = "SB-14", Length = "14\"", Price = price, IsActive = true };
            var inventory = new Inventory { Id = Guid.NewGuid(), ProductVariant = variant, ProductVariantId = variant.Id, Quantity = stockQuantity };

            dbContext.Categories.Add(category);
            dbContext.Products.Add(product);
            dbContext.ProductVariants.Add(variant);
            dbContext.Inventories.Add(inventory);

            return (category, product, variant, inventory);
        }

        [Fact]
        public async Task CreateOrderAsync_CreatesOrder_WithCorrectTotalsAndDecrementsInventory()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (_, _, variant, _) = SeedProductWithVariant(dbContext, stockQuantity: 10, price: 1200m);
            await dbContext.SaveChangesAsync();

            var sut = new OrderService(dbContext);
            var request = new CreateOrderRequest("Jane Doe", "jane@example.com", [new CreateOrderItemRequest(variant.Id, 3)], "082 123 4567");

            var result = await sut.CreateOrderAsync(request, CancellationToken.None);

            Assert.Equal(3600m, result.TotalAmount);
            Assert.Equal("Pending", result.Status);
            var item = Assert.Single(result.Items);
            Assert.Equal(1200m, item.UnitPrice);
            Assert.Equal(3600m, item.Subtotal);
            Assert.Equal(3, item.Quantity);

            var updatedVariant = await dbContext.ProductVariants.Include(v => v.Inventory).SingleAsync(v => v.Id == variant.Id);
            Assert.Equal(7, updatedVariant.Inventory!.Quantity);
        }

        [Fact]
        public async Task CreateOrderAsync_Throws_WhenVariantDoesNotExist()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var sut = new OrderService(dbContext);
            var request = new CreateOrderRequest("Jane Doe", "jane@example.com", [new CreateOrderItemRequest(Guid.NewGuid(), 1)], "082 123 4567");

            await Assert.ThrowsAsync<ValidationException>(() => sut.CreateOrderAsync(request, CancellationToken.None));
        }

        [Fact]
        public async Task CreateOrderAsync_Throws_WhenVariantIsInactive()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (_, _, variant, _) = SeedProductWithVariant(dbContext, stockQuantity: 10);
            variant.IsActive = false;
            await dbContext.SaveChangesAsync();

            var sut = new OrderService(dbContext);
            var request = new CreateOrderRequest("Jane Doe", "jane@example.com", [new CreateOrderItemRequest(variant.Id, 1)], "082 123 4567");

            await Assert.ThrowsAsync<ValidationException>(() => sut.CreateOrderAsync(request, CancellationToken.None));
        }

        [Fact]
        public async Task CreateOrderAsync_Throws_AndLeavesStockUntouched_WhenProductIsInactive()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (_, product, variant, _) = SeedProductWithVariant(dbContext, stockQuantity: 10);
            product.IsActive = false;
            await dbContext.SaveChangesAsync();

            var sut = new OrderService(dbContext);
            var request = new CreateOrderRequest("Jane Doe", "jane@example.com", [new CreateOrderItemRequest(variant.Id, 1)], "082 123 4567");

            var ex = await Assert.ThrowsAsync<ValidationException>(() => sut.CreateOrderAsync(request, CancellationToken.None));
            Assert.Contains("no longer available", ex.Message);
            Assert.Equal(10, (await dbContext.Inventories.SingleAsync()).Quantity);
            Assert.Empty(await dbContext.Orders.ToListAsync());
        }

        [Fact]
        public async Task CreateOrderAsync_Throws_WhenProductsCategoryIsInactive()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (category, _, variant, _) = SeedProductWithVariant(dbContext, stockQuantity: 10);
            category.IsActive = false;
            await dbContext.SaveChangesAsync();

            var sut = new OrderService(dbContext);
            var request = new CreateOrderRequest("Jane Doe", "jane@example.com", [new CreateOrderItemRequest(variant.Id, 1)], "082 123 4567");

            var ex = await Assert.ThrowsAsync<ValidationException>(() => sut.CreateOrderAsync(request, CancellationToken.None));
            Assert.Contains("no longer available", ex.Message);
        }

        [Fact]
        public async Task CreateOrderAsync_Throws_WhenInsufficientStock()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (_, _, variant, _) = SeedProductWithVariant(dbContext, stockQuantity: 2);
            await dbContext.SaveChangesAsync();

            var sut = new OrderService(dbContext);
            var request = new CreateOrderRequest("Jane Doe", "jane@example.com", [new CreateOrderItemRequest(variant.Id, 5)], "082 123 4567");

            var ex = await Assert.ThrowsAsync<StockConflictException>(() => sut.CreateOrderAsync(request, CancellationToken.None));
            Assert.Equal("Sorry, only 2 of Straight Bundle (14\") left.", ex.Message);

            var unchangedVariant = await dbContext.ProductVariants.Include(v => v.Inventory).SingleAsync(v => v.Id == variant.Id);
            Assert.Equal(2, unchangedVariant.Inventory!.Quantity);
        }

        [Fact]
        public async Task CreateOrderAsync_ReusesExistingCustomer_WhenEmailMatchesCaseInsensitively()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (_, _, variant, _) = SeedProductWithVariant(dbContext, stockQuantity: 10);
            var existingCustomer = new Customer { Id = Guid.NewGuid(), Name = "Jane Doe", Email = "jane@example.com", CreatedAt = DateTime.UtcNow };
            dbContext.Customers.Add(existingCustomer);
            await dbContext.SaveChangesAsync();

            var sut = new OrderService(dbContext);
            var request = new CreateOrderRequest("Jane Doe", "JANE@example.com", [new CreateOrderItemRequest(variant.Id, 1)], "082 123 4567");

            var result = await sut.CreateOrderAsync(request, CancellationToken.None);

            Assert.Equal(existingCustomer.Id, result.CustomerId);
            Assert.Equal(1, await dbContext.Customers.CountAsync());
        }

        [Fact]
        public async Task CreateOrderAsync_CreatesNewCustomer_WhenEmailNotFound()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (_, _, variant, _) = SeedProductWithVariant(dbContext, stockQuantity: 10);
            await dbContext.SaveChangesAsync();

            var sut = new OrderService(dbContext);
            var request = new CreateOrderRequest("New Customer", "new@example.com", [new CreateOrderItemRequest(variant.Id, 1)], "082 123 4567");

            var result = await sut.CreateOrderAsync(request, CancellationToken.None);

            Assert.Equal("new@example.com", result.CustomerEmail);
            Assert.Equal(1, await dbContext.Customers.CountAsync());
        }

        private static async Task<(ProductVariant Variant, OrderDto Order)> PlaceOrder(IAppDbContext dbContext, int stockQuantity, int orderQuantity)
        {
            var (_, _, variant, _) = SeedProductWithVariant(dbContext, stockQuantity: stockQuantity);
            await dbContext.SaveChangesAsync();

            var sut = new OrderService(dbContext);
            var request = new CreateOrderRequest("Jane Doe", "jane@example.com", [new CreateOrderItemRequest(variant.Id, orderQuantity)], "082 123 4567");
            var order = await sut.CreateOrderAsync(request, CancellationToken.None);

            return (variant, order);
        }

        [Fact]
        public async Task GetAllOrdersAsync_ReturnsAllOrders_NewestFirst()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (_, _, variant, _) = SeedProductWithVariant(dbContext, stockQuantity: 10);
            var customer = new Customer { Id = Guid.NewGuid(), Name = "Jane Doe", Email = "jane@example.com", CreatedAt = DateTime.UtcNow };
            dbContext.Customers.Add(customer);

            var olderOrder = new Order
            {
                Id = Guid.NewGuid(),
                Customer = customer,
                Status = OrderStatus.Pending,
                TotalAmount = 100m,
                CreatedAt = DateTime.UtcNow.AddDays(-1),
                UpdatedAt = DateTime.UtcNow.AddDays(-1),
                Items = [new OrderItem { Id = Guid.NewGuid(), ProductVariant = variant, Quantity = 1, UnitPrice = 100m, Subtotal = 100m }],
            };
            var newerOrder = new Order
            {
                Id = Guid.NewGuid(),
                Customer = customer,
                Status = OrderStatus.Pending,
                TotalAmount = 200m,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
                Items = [new OrderItem { Id = Guid.NewGuid(), ProductVariant = variant, Quantity = 2, UnitPrice = 100m, Subtotal = 200m }],
            };
            dbContext.Orders.AddRange(olderOrder, newerOrder);
            await dbContext.SaveChangesAsync();

            var sut = new OrderService(dbContext);
            var result = await sut.GetAllOrdersAsync(CancellationToken.None);

            Assert.Equal(2, result.Count);
            Assert.Equal(newerOrder.Id, result[0].Id);
            Assert.Equal(olderOrder.Id, result[1].Id);
        }

        [Fact]
        public async Task GetOrderByIdAsync_ReturnsOrder_WhenExists()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (_, order) = await PlaceOrder(dbContext, stockQuantity: 10, orderQuantity: 2);

            var sut = new OrderService(dbContext);
            var result = await sut.GetOrderByIdAsync(order.Id, CancellationToken.None);

            Assert.NotNull(result);
            Assert.Equal(order.Id, result.Id);
        }

        [Fact]
        public async Task GetOrderByIdAsync_ReturnsNull_WhenNotFound()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var sut = new OrderService(dbContext);

            var result = await sut.GetOrderByIdAsync(Guid.NewGuid(), CancellationToken.None);

            Assert.Null(result);
        }

        [Fact]
        public async Task UpdateOrderStatusAsync_UpdatesStatus_WhenNotInvolvingCancellation()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (_, order) = await PlaceOrder(dbContext, stockQuantity: 10, orderQuantity: 2);

            var sut = new OrderService(dbContext);
            var result = await sut.UpdateOrderStatusAsync(order.Id, "Confirmed", CancellationToken.None);

            Assert.Equal("Confirmed", result.Status);
        }

        [Fact]
        public async Task UpdateOrderStatusAsync_CancellingOrder_RestoresStock()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (variant, order) = await PlaceOrder(dbContext, stockQuantity: 10, orderQuantity: 3);
            // stock is now 7 after the order

            var sut = new OrderService(dbContext);
            await sut.UpdateOrderStatusAsync(order.Id, "Cancelled", CancellationToken.None);

            var updatedVariant = await dbContext.ProductVariants.Include(v => v.Inventory).SingleAsync(v => v.Id == variant.Id);
            Assert.Equal(10, updatedVariant.Inventory!.Quantity);
        }

        [Fact]
        public async Task UpdateOrderStatusAsync_UnCancellingOrder_ReDecrementsStock()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (variant, order) = await PlaceOrder(dbContext, stockQuantity: 10, orderQuantity: 3);

            var sut = new OrderService(dbContext);
            await sut.UpdateOrderStatusAsync(order.Id, "Cancelled", CancellationToken.None);
            await sut.UpdateOrderStatusAsync(order.Id, "Pending", CancellationToken.None);

            var updatedVariant = await dbContext.ProductVariants.Include(v => v.Inventory).SingleAsync(v => v.Id == variant.Id);
            Assert.Equal(7, updatedVariant.Inventory!.Quantity);
        }

        [Fact]
        public async Task UpdateOrderStatusAsync_UnCancelling_Throws_WhenStockNoLongerSufficient()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (variant, order) = await PlaceOrder(dbContext, stockQuantity: 10, orderQuantity: 3);

            var sut = new OrderService(dbContext);
            await sut.UpdateOrderStatusAsync(order.Id, "Cancelled", CancellationToken.None);

            // Stock (now restored to 10) gets sold out by something else in the meantime.
            var trackedVariant = await dbContext.ProductVariants.Include(v => v.Inventory).SingleAsync(v => v.Id == variant.Id);
            trackedVariant.Inventory!.Quantity = 0;
            await dbContext.SaveChangesAsync();

            var ex = await Assert.ThrowsAsync<StockConflictException>(() => sut.UpdateOrderStatusAsync(order.Id, "Pending", CancellationToken.None));
            Assert.Contains("has 0 left and the order needs 3", ex.Message);

            var unchangedVariant = await dbContext.ProductVariants.Include(v => v.Inventory).SingleAsync(v => v.Id == variant.Id);
            Assert.Equal(0, unchangedVariant.Inventory!.Quantity);
        }

        [Fact]
        public async Task UpdateOrderStatusAsync_SameStatus_DoesNotTouchStock()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (variant, order) = await PlaceOrder(dbContext, stockQuantity: 10, orderQuantity: 3);

            var sut = new OrderService(dbContext);
            await sut.UpdateOrderStatusAsync(order.Id, "Pending", CancellationToken.None);

            var updatedVariant = await dbContext.ProductVariants.Include(v => v.Inventory).SingleAsync(v => v.Id == variant.Id);
            Assert.Equal(7, updatedVariant.Inventory!.Quantity);
        }

        [Fact]
        public async Task UpdateOrderStatusAsync_Throws_WhenStatusIsInvalid()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (_, order) = await PlaceOrder(dbContext, stockQuantity: 10, orderQuantity: 1);

            var sut = new OrderService(dbContext);
            await Assert.ThrowsAsync<ValidationException>(() => sut.UpdateOrderStatusAsync(order.Id, "NotARealStatus", CancellationToken.None));
        }

        [Fact]
        public async Task UpdateOrderStatusAsync_Throws_WhenOrderNotFound()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var sut = new OrderService(dbContext);

            await Assert.ThrowsAsync<KeyNotFoundException>(() => sut.UpdateOrderStatusAsync(Guid.NewGuid(), "Confirmed", CancellationToken.None));
        }
    }
}
