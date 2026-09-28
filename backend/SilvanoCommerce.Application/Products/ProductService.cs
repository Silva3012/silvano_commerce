

using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;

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

        public async Task<ProductDto?> GetProductByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            return await dbContext.Products
                .Where(p => p.Id == id)
                .Include(p => p.Category)
                .Select(p => new ProductDto(
                    p.Id,
                    p.Name,
                    p.Description,
                    p.BasePrice,
                    p.CategoryId,
                    p.Category.Name,
                    p.IsActive
                )).SingleOrDefaultAsync(cancellationToken);
        }
    }
}