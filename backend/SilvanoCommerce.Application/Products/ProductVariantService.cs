using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Products
{
    public class ProductVariantService(IAppDbContext dbContext)
    {
        public async Task<ProductVariantDto> CreateVariantAsync(Guid productId, CreateVariantRequest request, CancellationToken cancellationToken = default)
        {
            var productExists = await dbContext.Products.AnyAsync(p => p.Id == productId, cancellationToken);
            if (!productExists)
            {
                throw new KeyNotFoundException($"Product '{productId}' was not found.");
            }

            var skuTaken = await dbContext.ProductVariants.AnyAsync(v => v.Sku == request.Sku, cancellationToken);
            if (skuTaken)
            {
                throw new ValidationException($"SKU '{request.Sku}' is already in use.");
            }

            var variant = new ProductVariant
            {
                Id = Guid.NewGuid(),
                ProductId = productId,
                Sku = request.Sku,
                Length = request.Length,
                Colour = request.Colour,
                Texture = request.Texture,
                Size = request.Size,
                Price = request.Price,
                IsActive = true,
            };

            dbContext.ProductVariants.Add(variant);
            dbContext.Inventories.Add(new Inventory
            {
                Id = Guid.NewGuid(),
                ProductVariantId = variant.Id,
                Quantity = 0,
                UpdatedAt = DateTime.UtcNow,
            });

            await dbContext.SaveChangesAsync(cancellationToken);

            return ToDto(variant, stockQuantity: 0);
        }

        public async Task<ProductVariantDto> UpdateVariantAsync(Guid productId, Guid variantId, UpdateVariantRequest request, CancellationToken cancellationToken = default)
        {
            var variant = await dbContext.ProductVariants
                .Include(v => v.Inventory)
                .SingleOrDefaultAsync(v => v.Id == variantId && v.ProductId == productId, cancellationToken)
                ?? throw new KeyNotFoundException($"Variant '{variantId}' was not found for product '{productId}'.");

            var skuTakenByAnother = await dbContext.ProductVariants
                .AnyAsync(v => v.Sku == request.Sku && v.Id != variantId, cancellationToken);
            if (skuTakenByAnother)
            {
                throw new ValidationException($"SKU '{request.Sku}' is already in use.");
            }

            variant.Sku = request.Sku;
            variant.Length = request.Length;
            variant.Colour = request.Colour;
            variant.Texture = request.Texture;
            variant.Size = request.Size;
            variant.Price = request.Price;

            await dbContext.SaveChangesAsync(cancellationToken);

            return ToDto(variant, variant.Inventory?.Quantity ?? 0);
        }

        public async Task DeactivateVariantAsync(Guid productId, Guid variantId, CancellationToken cancellationToken = default)
        {
            var variant = await dbContext.ProductVariants
                .SingleOrDefaultAsync(v => v.Id == variantId && v.ProductId == productId, cancellationToken)
                ?? throw new KeyNotFoundException($"Variant '{variantId}' was not found for product '{productId}'.");

            variant.IsActive = false;

            await dbContext.SaveChangesAsync(cancellationToken);
        }

        public async Task ReactivateVariantAsync(Guid productId, Guid variantId, CancellationToken cancellationToken = default)
        {
            var variant = await dbContext.ProductVariants
                .SingleOrDefaultAsync(v => v.Id == variantId && v.ProductId == productId, cancellationToken)
                ?? throw new KeyNotFoundException($"Variant '{variantId}' was not found for product '{productId}'.");

            variant.IsActive = true;

            await dbContext.SaveChangesAsync(cancellationToken);
        }

        private static ProductVariantDto ToDto(ProductVariant variant, int stockQuantity)
        {
            return new ProductVariantDto(
                variant.Id,
                variant.Sku,
                variant.Length,
                variant.Colour,
                variant.Texture,
                variant.Size,
                variant.Price,
                variant.IsActive,
                stockQuantity
            );
        }
    }
}
