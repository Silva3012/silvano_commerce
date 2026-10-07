

using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Products
{
    public class ProductService(IAppDbContext dbContext)
    {
        public async Task<List<ProductDto>> GetAllProductsAsync(CancellationToken cancellationToken)
        {
            return await dbContext.Products
                  .Where(p => p.IsActive)
                  .Include(p => p.Category)
                  .Select(p => new ProductDto(
                      p.Id,
                      p.Name,
                      p.Description,
                      p.BasePrice,
                      p.CategoryId,
                      p.Category.Name,
                      p.IsActive
                  )).ToListAsync(cancellationToken);
        }

        public async Task<ProductDetailDto?> GetProductByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            return await dbContext.Products
                .Where(p => p.Id == id)
                .Include(p => p.Category)
                .Select(p => new ProductDetailDto(
                    p.Id,
                    p.Name,
                    p.Description,
                    p.BasePrice,
                    p.CategoryId,
                    p.Category.Name,
                    p.IsActive,
                    p.Variants
                        .Where(v => v.IsActive)
                        .Select(v => new ProductVariantDto(
                            v.Id,
                            v.Sku,
                            v.Length,
                            v.Colour,
                            v.Texture,
                            v.Price,
                            v.IsActive,
                            v.Inventory != null ? v.Inventory.Quantity : 0
                        )).ToList()
                )).SingleOrDefaultAsync(cancellationToken);
        }

        public async Task<ProductDto> CreateProductAsync(CreateProductRequest request, CancellationToken cancellationToken = default)
        {
            var category = await dbContext.Categories
                .SingleOrDefaultAsync(c => c.Id == request.CategoryId && c.IsActive == true, cancellationToken)
                ?? throw new ValidationException("CategoryId does not reference an existing, active category.");

            var product = new Product
            {
                Id = Guid.NewGuid(),
                Name = request.Name,
                Description = request.Description,
                CategoryId = request.CategoryId,
                BasePrice = request.BasePrice,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            };

            dbContext.Products.Add(product);
            await dbContext.SaveChangesAsync(cancellationToken);

            return new ProductDto(product.Id, product.Name, product.Description, product.BasePrice, product.CategoryId, category.Name, product.IsActive);
        }

        public async Task<ProductDto> UpdateProductAsync(Guid id, UpdateProductRequest request, CancellationToken cancellationToken = default)
        {
            var product = await dbContext.Products.SingleOrDefaultAsync(p => p.Id == id, cancellationToken)
                ?? throw new KeyNotFoundException($"Product '{id}' was not found.");

            var category = await dbContext.Categories
                .SingleOrDefaultAsync(c => c.Id == request.CategoryId && c.IsActive == true, cancellationToken)
                ?? throw new ValidationException("CategoryId does not reference an existing, active category.");

            product.Name = request.Name;
            product.Description = request.Description;
            product.CategoryId = request.CategoryId;
            product.BasePrice = request.BasePrice;
            product.UpdatedAt = DateTime.UtcNow;

            await dbContext.SaveChangesAsync(cancellationToken);

            return new ProductDto(product.Id, product.Name, product.Description, product.BasePrice, product.CategoryId, category.Name, product.IsActive);
        }

        public async Task DeactivateProductAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var product = await dbContext.Products.SingleOrDefaultAsync(p => p.Id == id, cancellationToken)
                ?? throw new KeyNotFoundException($"Product '{id}' was not found.");

            product.IsActive = false;
            product.UpdatedAt = DateTime.UtcNow;

            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}