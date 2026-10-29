using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Images;

namespace SilvanoCommerce.Application.Products
{
    public class ProductImageService(IAppDbContext dbContext, IImageStorage imageStorage)
    {
        private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "image/jpeg", "image/png", "image/webp"
        };

        public async Task<ProductDto> UploadProductImageAsync(
            Guid productId,
            Stream content,
            string contentType,
            string fileName,
            CancellationToken cancellationToken = default)
        {
            if (!AllowedContentTypes.Contains(contentType))
            {
                throw new ValidationException(
                    $"Unsupported image type '{contentType}'. Allowed types: image/jpeg, image/png, image/webp.");
            }

            var product = await dbContext.Products
                .Include(p => p.Category)
                .SingleOrDefaultAsync(p => p.Id == productId, cancellationToken)
                ?? throw new KeyNotFoundException($"Product '{productId}' was not found.");

            // Clean up the old blob on re-upload so replacing an image doesn't leave an
            // orphaned file behind in storage.
            if (product.ImageUrl is not null)
            {
                await imageStorage.DeleteAsync(product.ImageUrl, cancellationToken);
            }

            product.ImageUrl = await imageStorage.UploadAsync(productId, content, contentType, fileName, cancellationToken);
            product.UpdatedAt = DateTime.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);

            var isAvailable = await dbContext.ProductVariants
                .AnyAsync(v => v.ProductId == product.Id && v.IsActive && v.Inventory != null && v.Inventory.Quantity > 0, cancellationToken);

            return new ProductDto(
                product.Id, product.Name, product.Description, product.BasePrice,
                product.CategoryId, product.Category.Name, product.IsActive, product.ImageUrl, isAvailable);
        }

        public async Task RemoveProductImageAsync(Guid productId, CancellationToken cancellationToken = default)
        {
            var product = await dbContext.Products.SingleOrDefaultAsync(p => p.Id == productId, cancellationToken)
                ?? throw new KeyNotFoundException($"Product '{productId}' was not found.");

            if (product.ImageUrl is null)
            {
                return;
            }

            await imageStorage.DeleteAsync(product.ImageUrl, cancellationToken);
            product.ImageUrl = null;
            product.UpdatedAt = DateTime.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}
