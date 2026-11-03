using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Products;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Products
{
    public class ProductServiceTests
    {
        private static IAppDbContext CreateContext(string dbName)
        {
            var options = new DbContextOptionsBuilder<TestDbContext>()
                .UseInMemoryDatabase(databaseName: dbName)
                .Options;

            var context = new TestDbContext(options);
            return context;
        }

        [Fact]
        public async Task GetAllProductsAsync_ExcludesInactiveProducts()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());

            var category = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };

            var activeProduct = new Product
            {
                Id = Guid.NewGuid(),
                Name = "Straight Bundle",
                Category = category,
                CategoryId = category.Id,
                BasePrice = 1200m,
                IsActive = true
            };

            var inactiveProduct = new Product
            {
                Id = Guid.NewGuid(),
                Name = "Discontinued Bundle",
                Category = category,
                CategoryId = category.Id,
                BasePrice = 1200m,
                IsActive = false
            };

            dbContext.Categories.Add(category);
            dbContext.Products.AddRange(activeProduct, inactiveProduct);
            await dbContext.SaveChangesAsync();

            var sut = new ProductService(dbContext);

            // Act
            var result = await sut.GetAllProductsAsync(CancellationToken.None);

            // Assert
            Assert.Single(result);
            Assert.Equal(activeProduct.Id, result[0].Id);
        }

        [Fact]
        public async Task GetAllProductsAsync_IncludesInactiveProducts_WhenFilterRequestsIt()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());

            var category = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };

            var activeProduct = new Product
            {
                Id = Guid.NewGuid(),
                Name = "Straight Bundle",
                Category = category,
                CategoryId = category.Id,
                BasePrice = 1200m,
                IsActive = true
            };

            var inactiveProduct = new Product
            {
                Id = Guid.NewGuid(),
                Name = "Discontinued Bundle",
                Category = category,
                CategoryId = category.Id,
                BasePrice = 1200m,
                IsActive = false
            };

            dbContext.Categories.Add(category);
            dbContext.Products.AddRange(activeProduct, inactiveProduct);
            await dbContext.SaveChangesAsync();

            var sut = new ProductService(dbContext);

            // Act
            var result = await sut.GetAllProductsAsync(new ProductFilter(IncludeInactive: true), CancellationToken.None);

            // Assert
            Assert.Equal(2, result.Count);
        }

        [Fact]
        public async Task GetAllProductsAsync_MapsProductFieldsCorrectly()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());

            var category = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };

            var product = new Product
            {
                Id = Guid.NewGuid(),
                Name = "Straight Bundle",
                Description = "100% virgin human hair, straight texture.",
                Category = category,
                CategoryId = category.Id,
                BasePrice = 1200m,
                IsActive = true
            };

            dbContext.Categories.Add(category);
            dbContext.Products.Add(product);
            await dbContext.SaveChangesAsync();

            var sut = new ProductService(dbContext);

            // Act
            var result = await sut.GetAllProductsAsync(CancellationToken.None);

            // Assert
            var dto = Assert.Single(result);
            Assert.Equal(product.Id, dto.Id);
            Assert.Equal(product.Name, dto.Name);
            Assert.Equal(product.Description, dto.Description);
            Assert.Equal(product.BasePrice, dto.BasePrice);
            Assert.Equal(category.Id, dto.CategoryId);
            Assert.Equal(category.Name, dto.CategoryName);
            Assert.Equal(product.IsActive, dto.IsActive);
        }

        private static (Category Wigs, Category Bundles, Product Wig, Product Bundle) SeedTwoCategoriesWithVariants(IAppDbContext dbContext)
        {
            var wigs = new Category { Id = Guid.NewGuid(), Name = "Wigs", IsActive = true };
            var bundles = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };

            var wig = new Product { Id = Guid.NewGuid(), Name = "Full Lace Wig", Category = wigs, CategoryId = wigs.Id, BasePrice = 3200m, IsActive = true };
            var bundle = new Product { Id = Guid.NewGuid(), Name = "Straight Bundle", Category = bundles, CategoryId = bundles.Id, BasePrice = 1200m, IsActive = true };

            var wigVariant = new ProductVariant { Id = Guid.NewGuid(), Product = wig, ProductId = wig.Id, Sku = "FLW-16", Length = "16\"", Colour = "Natural Black", Texture = "Straight", Price = 3200m, IsActive = true };
            var bundleVariantInStock = new ProductVariant { Id = Guid.NewGuid(), Product = bundle, ProductId = bundle.Id, Sku = "SB-14", Length = "14\"", Colour = "Dark Brown", Texture = "Straight", Price = 1200m, IsActive = true };
            var bundleVariantOutOfStock = new ProductVariant { Id = Guid.NewGuid(), Product = bundle, ProductId = bundle.Id, Sku = "SB-22", Length = "22\"", Colour = "Dark Brown", Texture = "Straight", Price = 1800m, IsActive = true };

            dbContext.Categories.AddRange(wigs, bundles);
            dbContext.Products.AddRange(wig, bundle);
            dbContext.ProductVariants.AddRange(wigVariant, bundleVariantInStock, bundleVariantOutOfStock);
            dbContext.Inventories.AddRange(
                new Inventory { Id = Guid.NewGuid(), ProductVariant = wigVariant, ProductVariantId = wigVariant.Id, Quantity = 5 },
                new Inventory { Id = Guid.NewGuid(), ProductVariant = bundleVariantInStock, ProductVariantId = bundleVariantInStock.Id, Quantity = 10 },
                new Inventory { Id = Guid.NewGuid(), ProductVariant = bundleVariantOutOfStock, ProductVariantId = bundleVariantOutOfStock.Id, Quantity = 0 }
            );

            return (wigs, bundles, wig, bundle);
        }

        [Fact]
        public async Task GetAllProductsAsync_FiltersByCategory()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (wigs, _, wig, _) = SeedTwoCategoriesWithVariants(dbContext);
            await dbContext.SaveChangesAsync();

            var sut = new ProductService(dbContext);

            var result = await sut.GetAllProductsAsync(new ProductFilter(Category: "wigs"), CancellationToken.None);

            Assert.Single(result);
            Assert.Equal(wig.Id, result[0].Id);
        }

        [Fact]
        public async Task GetAllProductsAsync_FiltersByColour()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (_, _, _, bundle) = SeedTwoCategoriesWithVariants(dbContext);
            await dbContext.SaveChangesAsync();

            var sut = new ProductService(dbContext);

            var result = await sut.GetAllProductsAsync(new ProductFilter(Colour: "dark brown"), CancellationToken.None);

            Assert.Single(result);
            Assert.Equal(bundle.Id, result[0].Id);
        }

        [Fact]
        public async Task GetAllProductsAsync_FiltersByLengthRange()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (_, _, wig, _) = SeedTwoCategoriesWithVariants(dbContext);
            await dbContext.SaveChangesAsync();

            var sut = new ProductService(dbContext);

            // Wig variant is 16"; bundle variants are 14" and 22" - only the wig falls in [15, 18].
            var result = await sut.GetAllProductsAsync(new ProductFilter(MinLength: 15m, MaxLength: 18m), CancellationToken.None);

            Assert.Single(result);
            Assert.Equal(wig.Id, result[0].Id);
        }

        [Fact]
        public async Task GetAllProductsAsync_CombinedFilters_RequireSameVariantToMatchAllCriteria()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (_, bundles, _, bundle) = SeedTwoCategoriesWithVariants(dbContext);
            await dbContext.SaveChangesAsync();

            var sut = new ProductService(dbContext);

            // Bundle's 14" variant is Dark Brown - matches all three together.
            var matching = await sut.GetAllProductsAsync(new ProductFilter(Category: "Bundles", Colour: "Dark Brown", MaxLength: 14m), CancellationToken.None);
            Assert.Single(matching);
            Assert.Equal(bundle.Id, matching[0].Id);

            // No single bundle variant is both Dark Brown and <= 10" - must return nothing.
            var nonMatching = await sut.GetAllProductsAsync(new ProductFilter(Category: "Bundles", Colour: "Dark Brown", MaxLength: 10m), CancellationToken.None);
            Assert.Empty(nonMatching);
        }

        [Fact]
        public async Task GetAllProductsAsync_IsAvailable_TrueWhenAnyVariantInStock()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (_, _, _, bundle) = SeedTwoCategoriesWithVariants(dbContext);
            await dbContext.SaveChangesAsync();

            var sut = new ProductService(dbContext);

            // Bundle has one in-stock (qty 10) and one out-of-stock (qty 0) variant - still available overall.
            var result = await sut.GetAllProductsAsync(CancellationToken.None);
            var bundleDto = Assert.Single(result, p => p.Id == bundle.Id);

            Assert.True(bundleDto.IsAvailable);
        }

        [Fact]
        public async Task GetAllProductsAsync_IsAvailable_FalseWhenAllVariantsOutOfStock()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var category = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };
            var product = new Product { Id = Guid.NewGuid(), Name = "Straight Bundle", Category = category, CategoryId = category.Id, BasePrice = 1200m, IsActive = true };
            var variant = new ProductVariant { Id = Guid.NewGuid(), Product = product, ProductId = product.Id, Sku = "SB-14", Price = 1200m, IsActive = true };

            dbContext.Categories.Add(category);
            dbContext.Products.Add(product);
            dbContext.ProductVariants.Add(variant);
            dbContext.Inventories.Add(new Inventory { Id = Guid.NewGuid(), ProductVariant = variant, ProductVariantId = variant.Id, Quantity = 0 });
            await dbContext.SaveChangesAsync();

            var sut = new ProductService(dbContext);

            var result = await sut.GetAllProductsAsync(CancellationToken.None);

            Assert.False(Assert.Single(result).IsAvailable);
        }

        [Fact]
        public async Task GetProductByIdAsync_ReturnsProduct_WhenExists()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());

            var category = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };

            var product = new Product
            {
                Id = Guid.NewGuid(),
                Name = "Straight Bundle",
                Description = "100% virgin human hair, straight texture.",
                Category = category,
                CategoryId = category.Id,
                BasePrice = 1200m,
                IsActive = true
            };

            dbContext.Categories.Add(category);
            dbContext.Products.Add(product);
            await dbContext.SaveChangesAsync();

            var sut = new ProductService(dbContext);

            // Act
            var result = await sut.GetProductByIdAsync(product.Id, cancellationToken: CancellationToken.None);

            // Assert
            Assert.NotNull(result);
            Assert.Equal(product.Id, result.Id);
            Assert.Equal(product.Name, result.Name);
            Assert.Equal(category.Id, result.CategoryId);
            Assert.Equal(category.Name, result.CategoryName);
        }

        [Fact]
        public async Task GetProductByIdAsync_ReturnsNull_WhenNotFound()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var sut = new ProductService(dbContext);

            // Act
            var result = await sut.GetProductByIdAsync(Guid.NewGuid(), cancellationToken: CancellationToken.None);

            // Assert
            Assert.Null(result);
        }

        [Fact]
        public async Task GetProductByIdAsync_IncludesActiveVariantsWithStockQuantity()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var category = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };
            var product = new Product
            {
                Id = Guid.NewGuid(),
                Name = "Straight Bundle",
                Category = category,
                CategoryId = category.Id,
                BasePrice = 1200m,
                IsActive = true
            };

            var activeVariant = new ProductVariant
            {
                Id = Guid.NewGuid(),
                Product = product,
                ProductId = product.Id,
                Sku = "SB-14",
                Length = "14\"",
                Price = 1200m,
                IsActive = true
            };

            var inactiveVariant = new ProductVariant
            {
                Id = Guid.NewGuid(),
                Product = product,
                ProductId = product.Id,
                Sku = "SB-18",
                Length = "18\"",
                Price = 1500m,
                IsActive = false
            };

            dbContext.Categories.Add(category);
            dbContext.Products.Add(product);
            dbContext.ProductVariants.AddRange(activeVariant, inactiveVariant);
            dbContext.Inventories.Add(new Inventory { Id = Guid.NewGuid(), ProductVariant = activeVariant, ProductVariantId = activeVariant.Id, Quantity = 25 });
            await dbContext.SaveChangesAsync();

            var sut = new ProductService(dbContext);

            // Act
            var result = await sut.GetProductByIdAsync(product.Id, cancellationToken: CancellationToken.None);

            // Assert
            Assert.NotNull(result);
            var variant = Assert.Single(result.Variants);
            Assert.Equal(activeVariant.Id, variant.Id);
            Assert.Equal(25, variant.StockQuantity);
        }

        [Fact]
        public async Task GetProductByIdAsync_IncludesInactiveVariants_WhenRequested()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var category = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };
            var product = new Product
            {
                Id = Guid.NewGuid(),
                Name = "Straight Bundle",
                Category = category,
                CategoryId = category.Id,
                BasePrice = 1200m,
                IsActive = true
            };

            var activeVariant = new ProductVariant
            {
                Id = Guid.NewGuid(),
                Product = product,
                ProductId = product.Id,
                Sku = "SB-14",
                Price = 1200m,
                IsActive = true
            };

            var inactiveVariant = new ProductVariant
            {
                Id = Guid.NewGuid(),
                Product = product,
                ProductId = product.Id,
                Sku = "SB-18",
                Price = 1500m,
                IsActive = false
            };

            dbContext.Categories.Add(category);
            dbContext.Products.Add(product);
            dbContext.ProductVariants.AddRange(activeVariant, inactiveVariant);
            await dbContext.SaveChangesAsync();

            var sut = new ProductService(dbContext);

            // Act
            var result = await sut.GetProductByIdAsync(product.Id, includeInactive: true, cancellationToken: CancellationToken.None);

            // Assert
            Assert.NotNull(result);
            Assert.Equal(2, result.Variants.Count);
        }

        [Fact]
        public async Task GetProductByIdAsync_ReturnsZeroStock_WhenVariantHasNoInventoryRow()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var category = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };
            var product = new Product
            {
                Id = Guid.NewGuid(),
                Name = "Straight Bundle",
                Category = category,
                CategoryId = category.Id,
                BasePrice = 1200m,
                IsActive = true
            };

            var variant = new ProductVariant
            {
                Id = Guid.NewGuid(),
                Product = product,
                ProductId = product.Id,
                Sku = "SB-14",
                Price = 1200m,
                IsActive = true
            };

            dbContext.Categories.Add(category);
            dbContext.Products.Add(product);
            dbContext.ProductVariants.Add(variant);
            await dbContext.SaveChangesAsync();

            var sut = new ProductService(dbContext);

            // Act
            var result = await sut.GetProductByIdAsync(product.Id, cancellationToken: CancellationToken.None);

            // Assert
            Assert.NotNull(result);
            Assert.Equal(0, Assert.Single(result.Variants).StockQuantity);
        }

        [Fact]
        public async Task CreateProductAsync_CreatesProduct_WhenCategoryExistsAndIsActive()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var category = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };
            dbContext.Categories.Add(category);
            await dbContext.SaveChangesAsync();

            var sut = new ProductService(dbContext);
            var request = new CreateProductRequest("Straight Bundle", "100% virgin human hair.", category.Id, 1200m);

            // Act
            var result = await sut.CreateProductAsync(request, CancellationToken.None);

            // Assert
            Assert.Equal(request.Name, result.Name);
            Assert.Equal(request.Description, result.Description);
            Assert.Equal(request.BasePrice, result.BasePrice);
            Assert.Equal(category.Id, result.CategoryId);
            Assert.Equal(category.Name, result.CategoryName);
            Assert.True(result.IsActive);
        }

        [Fact]
        public async Task CreateProductAsync_Throws_WhenCategoryDoesNotExist()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var sut = new ProductService(dbContext);
            var request = new CreateProductRequest("Straight Bundle", null, Guid.NewGuid(), 1200m);

            // Act & Assert
            await Assert.ThrowsAsync<ValidationException>(() => sut.CreateProductAsync(request, CancellationToken.None));
        }

        [Fact]
        public async Task CreateProductAsync_Throws_WhenCategoryIsInactive()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var category = new Category { Id = Guid.NewGuid(), Name = "Discontinued", IsActive = false };
            dbContext.Categories.Add(category);
            await dbContext.SaveChangesAsync();

            var sut = new ProductService(dbContext);
            var request = new CreateProductRequest("Straight Bundle", null, category.Id, 1200m);

            // Act & Assert
            await Assert.ThrowsAsync<ValidationException>(() => sut.CreateProductAsync(request, CancellationToken.None));
        }

        [Fact]
        public async Task UpdateProductAsync_UpdatesFields_WhenProductAndCategoryExist()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var originalCategory = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };
            var newCategory = new Category { Id = Guid.NewGuid(), Name = "Wigs", IsActive = true };
            var product = new Product
            {
                Id = Guid.NewGuid(),
                Name = "Straight Bundle",
                Category = originalCategory,
                CategoryId = originalCategory.Id,
                BasePrice = 1200m,
                IsActive = true
            };

            dbContext.Categories.AddRange(originalCategory, newCategory);
            dbContext.Products.Add(product);
            await dbContext.SaveChangesAsync();

            var sut = new ProductService(dbContext);
            var request = new UpdateProductRequest("Full Lace Wig", "Updated description.", newCategory.Id, 3200m);

            // Act
            var result = await sut.UpdateProductAsync(product.Id, request, CancellationToken.None);

            // Assert
            Assert.Equal(request.Name, result.Name);
            Assert.Equal(request.Description, result.Description);
            Assert.Equal(request.BasePrice, result.BasePrice);
            Assert.Equal(newCategory.Id, result.CategoryId);
            Assert.Equal(newCategory.Name, result.CategoryName);
        }

        [Fact]
        public async Task UpdateProductAsync_Throws_WhenProductDoesNotExist()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var sut = new ProductService(dbContext);
            var request = new UpdateProductRequest("Full Lace Wig", null, Guid.NewGuid(), 3200m);

            // Act & Assert
            await Assert.ThrowsAsync<KeyNotFoundException>(() => sut.UpdateProductAsync(Guid.NewGuid(), request, CancellationToken.None));
        }

        [Fact]
        public async Task DeactivateProductAsync_SetsIsActiveFalse_WhenProductExists()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var category = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };
            var product = new Product
            {
                Id = Guid.NewGuid(),
                Name = "Straight Bundle",
                Category = category,
                CategoryId = category.Id,
                BasePrice = 1200m,
                IsActive = true
            };

            dbContext.Categories.Add(category);
            dbContext.Products.Add(product);
            await dbContext.SaveChangesAsync();

            var sut = new ProductService(dbContext);

            // Act
            await sut.DeactivateProductAsync(product.Id, CancellationToken.None);

            // Assert
            var all = await dbContext.Products.ToListAsync();
            Assert.False(Assert.Single(all).IsActive);
        }

        [Fact]
        public async Task DeactivateProductAsync_Throws_WhenProductDoesNotExist()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var sut = new ProductService(dbContext);

            // Act & Assert
            await Assert.ThrowsAsync<KeyNotFoundException>(() => sut.DeactivateProductAsync(Guid.NewGuid(), CancellationToken.None));
        }

        [Fact]
        public async Task ReactivateProductAsync_SetsIsActiveTrue_AndProductIsPublicAgain()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var category = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };
            var product = new Product
            {
                Id = Guid.NewGuid(),
                Name = "Straight Bundle",
                Category = category,
                CategoryId = category.Id,
                BasePrice = 1200m,
                IsActive = false
            };

            dbContext.Categories.Add(category);
            dbContext.Products.Add(product);
            await dbContext.SaveChangesAsync();

            var sut = new ProductService(dbContext);

            // Act
            await sut.ReactivateProductAsync(product.Id, CancellationToken.None);

            // Assert - back in the public (active-only) listing
            var publicList = await sut.GetAllProductsAsync(CancellationToken.None);
            Assert.Equal(product.Id, Assert.Single(publicList).Id);
        }

        [Fact]
        public async Task ReactivateProductAsync_Throws_WhenProductDoesNotExist()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var sut = new ProductService(dbContext);

            // Act & Assert
            await Assert.ThrowsAsync<KeyNotFoundException>(() => sut.ReactivateProductAsync(Guid.NewGuid(), CancellationToken.None));
        }

        // --- Storefront visibility: a product is public only if it AND its category are active ---

        private static async Task<(Category Category, Product Product)> SeedAsync(
            IAppDbContext dbContext, bool categoryActive, bool productActive, string name = "Straight Bundle")
        {
            var category = new Category { Id = Guid.NewGuid(), Name = $"Cat-{name}", IsActive = categoryActive };
            var product = new Product
            {
                Id = Guid.NewGuid(),
                Name = name,
                Category = category,
                CategoryId = category.Id,
                BasePrice = 1200m,
                IsActive = productActive
            };
            dbContext.Categories.Add(category);
            dbContext.Products.Add(product);
            await dbContext.SaveChangesAsync();
            return (category, product);
        }

        [Fact]
        public async Task GetAllProductsAsync_HidesActiveProductInInactiveCategory_UnlessIncludeInactive()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (_, hidden) = await SeedAsync(dbContext, categoryActive: false, productActive: true, name: "Hidden");
            var (_, visible) = await SeedAsync(dbContext, categoryActive: true, productActive: true, name: "Visible");
            var sut = new ProductService(dbContext);

            var publicList = await sut.GetAllProductsAsync(CancellationToken.None);
            var adminList = await sut.GetAllProductsAsync(new ProductFilter(IncludeInactive: true), CancellationToken.None);

            Assert.Equal(visible.Id, Assert.Single(publicList).Id);
            Assert.Contains(adminList, p => p.Id == hidden.Id);
        }

        [Fact]
        public async Task GetProductByIdAsync_ReturnsNull_ForInactiveProduct_UnlessIncludeInactive()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (_, product) = await SeedAsync(dbContext, categoryActive: true, productActive: false);
            var sut = new ProductService(dbContext);

            Assert.Null(await sut.GetProductByIdAsync(product.Id, cancellationToken: CancellationToken.None));
            Assert.NotNull(await sut.GetProductByIdAsync(product.Id, includeInactive: true, cancellationToken: CancellationToken.None));
        }

        [Fact]
        public async Task GetProductByIdAsync_ReturnsNull_ForActiveProductInInactiveCategory()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (_, product) = await SeedAsync(dbContext, categoryActive: false, productActive: true);
            var sut = new ProductService(dbContext);

            Assert.Null(await sut.GetProductByIdAsync(product.Id, cancellationToken: CancellationToken.None));
        }

        [Fact]
        public async Task GetCandidateProductsAsync_ExcludesProductsInInactiveCategory()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (_, source) = await SeedAsync(dbContext, categoryActive: true, productActive: true, name: "Source");
            await SeedAsync(dbContext, categoryActive: false, productActive: true, name: "Hidden");
            var (_, visible) = await SeedAsync(dbContext, categoryActive: true, productActive: true, name: "Visible");
            var sut = new ProductService(dbContext);

            var candidates = await sut.GetCandidateProductsAsync(source.Id, CancellationToken.None);

            Assert.Equal(visible.Id, Assert.Single(candidates).Id);
        }

        [Fact]
        public async Task ReactivateProductAsync_Throws_AndStaysInactive_WhenCategoryIsInactive()
        {
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var (_, product) = await SeedAsync(dbContext, categoryActive: false, productActive: false);
            var sut = new ProductService(dbContext);

            var ex = await Assert.ThrowsAsync<ValidationException>(() => sut.ReactivateProductAsync(product.Id, CancellationToken.None));

            Assert.Contains("Reactivate the category first", ex.Message);
            Assert.False((await dbContext.Products.SingleAsync()).IsActive);
        }
    }
}