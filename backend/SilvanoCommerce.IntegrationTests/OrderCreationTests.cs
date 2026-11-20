using System.Net;
using System.Net.Http.Json;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Application.Products;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    [Collection("Postgres")]
    public class OrderCreationTests(PostgresWebApplicationFactory factory)
    {
        [Fact]
        public async Task CreateOrder_RealVariant_DecrementsStockAndComputesTotalFromServerPrice()
        {
            var client = factory.CreateClient();

            var products = await client.GetFromJsonAsync<List<ProductDto>>("/api/products?category=Bundles");
            var straightBundle = Assert.Single(products!, p => p.Name == "Straight Bundle");

            var beforeDetail = await client.GetFromJsonAsync<ProductDetailDto>($"/api/products/{straightBundle.Id}");
            // Pinned to a specific SKU (not "first variant with stock") so this test never
            // touches the same row as CreateOrder_InsufficientStock_RejectsAndLeavesStockUntouched,
            // which could otherwise run concurrently against the same shared Postgres container.
            var variant = beforeDetail!.Variants.Single(v => v.Sku == "SB-14");
            var stockBefore = variant.StockQuantity;

            var request = new CreateOrderRequest(
                "Integration Test Customer",
                $"integration-test-{Guid.NewGuid()}@example.com",
                [new CreateOrderItemRequest(variant.Id, 1)], "082 123 4567");

            var response = await client.PostAsJsonAsync("/api/orders", request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var order = await response.Content.ReadFromJsonAsync<OrderDto>();
            Assert.NotNull(order);
            Assert.Equal(variant.Price, order!.TotalAmount);

            var afterDetail = await client.GetFromJsonAsync<ProductDetailDto>($"/api/products/{straightBundle.Id}");
            var variantAfter = afterDetail!.Variants.Single(v => v.Id == variant.Id);
            Assert.Equal(stockBefore - 1, variantAfter.StockQuantity);
        }

        [Fact]
        public async Task CreateOrder_InsufficientStock_RejectsAndLeavesStockUntouched()
        {
            var client = factory.CreateClient();

            var products = await client.GetFromJsonAsync<List<ProductDto>>("/api/products?category=Bundles");
            var straightBundle = Assert.Single(products!, p => p.Name == "Straight Bundle");
            var detail = await client.GetFromJsonAsync<ProductDetailDto>($"/api/products/{straightBundle.Id}");
            var variant = detail!.Variants.Single(v => v.Sku == "SB-22");

            var request = new CreateOrderRequest(
                "Integration Test Customer",
                $"integration-test-{Guid.NewGuid()}@example.com",
                [new CreateOrderItemRequest(variant.Id, variant.StockQuantity + 1000)], "082 123 4567");

            var response = await client.PostAsJsonAsync("/api/orders", request);
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.StartsWith("Sorry, only", await response.Content.ReadAsStringAsync());

            var afterDetail = await client.GetFromJsonAsync<ProductDetailDto>($"/api/products/{straightBundle.Id}");
            var variantAfter = afterDetail!.Variants.Single(v => v.Id == variant.Id);
            Assert.Equal(variant.StockQuantity, variantAfter.StockQuantity);
        }
    }
}
