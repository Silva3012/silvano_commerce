using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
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
            var request = new CreateOrderRequest("Jane Doe", "jane@example.com", [new CreateOrderItemRequest(variant.Id, 3)]);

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
            var request = new CreateOrderRequest("Jane Doe", "jane@example.com", [new CreateOrderItemRequest(Guid.NewGuid(), 1)]);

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
            var request = new CreateOrderRequest("Jane Doe", "jane@example.com", [new CreateOrderItemRequest(variant.Id, 1)]);

            await Assert.ThrowsAsync<ValidationException>(() => sut.CreateOrderAsync(request, CancellationToken.None));
        }

        [Fact]
        public async Task CreateOrderAsync_Throws_WhenInsufficientStock()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (_, _, variant, _) = SeedProductWithVariant(dbContext, stockQuantity: 2);
            await dbContext.SaveChangesAsync();

            var sut = new OrderService(dbContext);
            var request = new CreateOrderRequest("Jane Doe", "jane@example.com", [new CreateOrderItemRequest(variant.Id, 5)]);

            await Assert.ThrowsAsync<ValidationException>(() => sut.CreateOrderAsync(request, CancellationToken.None));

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
            var request = new CreateOrderRequest("Jane Doe", "JANE@example.com", [new CreateOrderItemRequest(variant.Id, 1)]);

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
            var request = new CreateOrderRequest("New Customer", "new@example.com", [new CreateOrderItemRequest(variant.Id, 1)]);

            var result = await sut.CreateOrderAsync(request, CancellationToken.None);

            Assert.Equal("new@example.com", result.CustomerEmail);
            Assert.Equal(1, await dbContext.Customers.CountAsync());
        }
    }
}
