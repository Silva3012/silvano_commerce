using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Categories
{
    public class CategoryService(IAppDbContext dbContext)
    {
        public async Task<List<CategoryDto>> GetAllCategoriesAsync(bool includeInactive = false, CancellationToken cancellationToken = default)
        {
            IQueryable<Category> query = dbContext.Categories;

            if (!includeInactive)
            {
                query = query.Where(c => c.IsActive == true);
            }

            return await query
                .Select(c => new CategoryDto(c.Id, c.Name, c.Description, c.IsActive == true))
                .ToListAsync(cancellationToken);
        }

        public async Task<CategoryDto> CreateCategoryAsync(CreateCategoryRequest request, CancellationToken cancellationToken = default)
        {
            var category = new Category
            {
                Id = Guid.NewGuid(),
                Name = request.Name,
                Description = request.Description,
                IsActive = true,
            };

            dbContext.Categories.Add(category);
            await dbContext.SaveChangesAsync(cancellationToken);

            return new CategoryDto(category.Id, category.Name, category.Description, category.IsActive == true);
        }

        public async Task<CategoryDto> UpdateCategoryAsync(Guid id, UpdateCategoryRequest request, CancellationToken cancellationToken = default)
        {
            var category = await dbContext.Categories.SingleOrDefaultAsync(c => c.Id == id, cancellationToken)
                ?? throw new KeyNotFoundException($"Category '{id}' was not found.");

            category.Name = request.Name;
            category.Description = request.Description;

            await dbContext.SaveChangesAsync(cancellationToken);

            return new CategoryDto(category.Id, category.Name, category.Description, category.IsActive == true);
        }

        public async Task DeactivateCategoryAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var category = await dbContext.Categories.SingleOrDefaultAsync(c => c.Id == id, cancellationToken)
                ?? throw new KeyNotFoundException($"Category '{id}' was not found.");

            category.IsActive = false;

            await dbContext.SaveChangesAsync(cancellationToken);
        }

        public async Task ReactivateCategoryAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var category = await dbContext.Categories.SingleOrDefaultAsync(c => c.Id == id, cancellationToken)
                ?? throw new KeyNotFoundException($"Category '{id}' was not found.");

            category.IsActive = true;

            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}
