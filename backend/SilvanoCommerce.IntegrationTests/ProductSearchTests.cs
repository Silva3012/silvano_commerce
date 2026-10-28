using System.Net.Http.Json;
using SilvanoCommerce.Application.Products;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    [Collection("Postgres")]
    public class ProductSearchTests(PostgresWebApplicationFactory factory)
    {
        [Fact]
        public async Task GetProducts_FilteredByCategory_ReturnsOnlyThatCategory()
        {
            var client = factory.CreateClient();

            var products = await client.GetFromJsonAsync<List<ProductDto>>("/api/products?category=Bundles");

            Assert.NotNull(products);
            Assert.NotEmpty(products!);
            Assert.All(products!, p => Assert.Equal("Bundles", p.CategoryName));
            Assert.Contains(products!, p => p.Name == "Straight Bundle");
            Assert.Contains(products!, p => p.Name == "Body Wave Bundle");
        }

        [Fact]
        public async Task GetProducts_FilteredByNonexistentCategory_ReturnsEmpty()
        {
            var client = factory.CreateClient();

            var products = await client.GetFromJsonAsync<List<ProductDto>>("/api/products?category=NoSuchCategory");

            Assert.NotNull(products);
            Assert.Empty(products!);
        }
    }
}
