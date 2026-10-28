using System.Net;
using System.Net.Http.Json;
using SilvanoCommerce.Application.Products;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    [Collection("Postgres")]
    public class ProductRetrievalTests(PostgresWebApplicationFactory factory)
    {
        [Fact]
        public async Task GetProductById_RealSeededProduct_ReturnsItsOwnData()
        {
            var client = factory.CreateClient();

            var products = await client.GetFromJsonAsync<List<ProductDto>>("/api/products");
            Assert.NotNull(products);
            var expected = Assert.Single(products!, p => p.Name == "Straight Bundle");

            var response = await client.GetAsync($"/api/products/{expected.Id}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var detail = await response.Content.ReadFromJsonAsync<ProductDetailDto>();
            Assert.NotNull(detail);
            Assert.Equal(expected.Id, detail!.Id);
            Assert.Equal("Straight Bundle", detail.Name);
            Assert.NotEmpty(detail.Variants);
        }

        [Fact]
        public async Task GetProductById_UnknownId_ReturnsNotFound()
        {
            var client = factory.CreateClient();

            var response = await client.GetAsync($"/api/products/{Guid.NewGuid()}");

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }
}
