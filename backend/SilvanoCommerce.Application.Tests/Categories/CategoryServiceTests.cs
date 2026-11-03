using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Categories;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Categories
{
    public class CategoryServiceTests
    {
        private static IAppDbContext CreateContext(string dbName)
        {
            var options = new DbContextOptionsBuilder<TestDbContext>()
                .UseInMemoryDatabase(databaseName: dbName)
                .Options;

            return new TestDbContext(options);
        }

        [Fact]
        public async Task GetAllCategoriesAsync_ExcludesInactiveCategories()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var active = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };
            var inactive = new Category { Id = Guid.NewGuid(), Name = "Discontinued", IsActive = false };
            dbContext.Categories.AddRange(active, inactive);
            await dbContext.SaveChangesAsync();

            var sut = new CategoryService(dbContext);

            // Act
            var result = await sut.GetAllCategoriesAsync(cancellationToken: CancellationToken.None);

            // Assert
            Assert.Single(result);
            Assert.Equal(active.Id, result[0].Id);
        }

        [Fact]
        public async Task GetAllCategoriesAsync_IncludesInactiveCategories_WhenRequested()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var active = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };
            var inactive = new Category { Id = Guid.NewGuid(), Name = "Discontinued", IsActive = false };
            dbContext.Categories.AddRange(active, inactive);
            await dbContext.SaveChangesAsync();

            var sut = new CategoryService(dbContext);

            // Act
            var result = await sut.GetAllCategoriesAsync(includeInactive: true, cancellationToken: CancellationToken.None);

            // Assert
            Assert.Equal(2, result.Count);
        }

        [Fact]
        public async Task CreateCategoryAsync_CreatesActiveCategory()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var sut = new CategoryService(dbContext);
            var request = new CreateCategoryRequest("Wigs", "Full and partial lace wigs.");

            // Act
            var result = await sut.CreateCategoryAsync(request, CancellationToken.None);

            // Assert
            Assert.Equal(request.Name, result.Name);
            Assert.Equal(request.Description, result.Description);
            Assert.True(result.IsActive);
        }

        [Fact]
        public async Task UpdateCategoryAsync_UpdatesFields_WhenCategoryExists()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var category = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };
            dbContext.Categories.Add(category);
            await dbContext.SaveChangesAsync();

            var sut = new CategoryService(dbContext);
            var request = new UpdateCategoryRequest("Hair Bundles", "Updated description.");

            // Act
            var result = await sut.UpdateCategoryAsync(category.Id, request, CancellationToken.None);

            // Assert
            Assert.Equal(request.Name, result.Name);
            Assert.Equal(request.Description, result.Description);
        }

        [Fact]
        public async Task UpdateCategoryAsync_Throws_WhenCategoryDoesNotExist()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var sut = new CategoryService(dbContext);
            var request = new UpdateCategoryRequest("Hair Bundles", null);

            // Act & Assert
            await Assert.ThrowsAsync<KeyNotFoundException>(() => sut.UpdateCategoryAsync(Guid.NewGuid(), request, CancellationToken.None));
        }

        [Fact]
        public async Task DeactivateCategoryAsync_SetsIsActiveFalse_WhenCategoryExists()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var category = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = true };
            dbContext.Categories.Add(category);
            await dbContext.SaveChangesAsync();

            var sut = new CategoryService(dbContext);

            // Act
            await sut.DeactivateCategoryAsync(category.Id, CancellationToken.None);

            // Assert
            var all = await dbContext.Categories.ToListAsync();
            Assert.False(Assert.Single(all).IsActive);
        }

        [Fact]
        public async Task DeactivateCategoryAsync_Throws_WhenCategoryDoesNotExist()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var sut = new CategoryService(dbContext);

            // Act & Assert
            await Assert.ThrowsAsync<KeyNotFoundException>(() => sut.DeactivateCategoryAsync(Guid.NewGuid(), CancellationToken.None));
        }

        [Fact]
        public async Task ReactivateCategoryAsync_SetsIsActiveTrue_AndCategoryIsPublicAgain()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var category = new Category { Id = Guid.NewGuid(), Name = "Bundles", IsActive = false };
            dbContext.Categories.Add(category);
            await dbContext.SaveChangesAsync();

            var sut = new CategoryService(dbContext);

            // Act
            await sut.ReactivateCategoryAsync(category.Id, CancellationToken.None);

            // Assert - visible again in the public (active-only) listing
            var publicList = await sut.GetAllCategoriesAsync(includeInactive: false, CancellationToken.None);
            Assert.Equal(category.Id, Assert.Single(publicList).Id);
        }

        [Fact]
        public async Task ReactivateCategoryAsync_Throws_WhenCategoryDoesNotExist()
        {
            // Arrange
            var dbContext = CreateContext(Guid.NewGuid().ToString());
            var sut = new CategoryService(dbContext);

            // Act & Assert
            await Assert.ThrowsAsync<KeyNotFoundException>(() => sut.ReactivateCategoryAsync(Guid.NewGuid(), CancellationToken.None));
        }
    }
}
