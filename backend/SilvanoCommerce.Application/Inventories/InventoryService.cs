using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Inventories
{
    public class InventoryService(IAppDbContext dbContext)
    {
        private const int LowStockThreshold = 5;

        public async Task<List<InventoryDto>> GetAllInventoryAsync(bool lowStockOnly = false, CancellationToken cancellationToken = default)
        {
            var query = dbContext.ProductVariants
                .Include(v => v.Product)
                .Include(v => v.Inventory)
                .Where(v => v.IsActive);

            var variants = await query.ToListAsync(cancellationToken);

            return variants
                .Select(v => ToDto(v))
                .Where(dto => !lowStockOnly || dto.Quantity <= LowStockThreshold)
                .OrderBy(dto => dto.Quantity)
                .ToList();
        }

        public async Task<InventoryDto> UpdateStockAsync(Guid productVariantId, UpdateStockRequest request, CancellationToken cancellationToken = default)
        {
            var variant = await dbContext.ProductVariants
                .Include(v => v.Product)
                .Include(v => v.Inventory)
                .SingleOrDefaultAsync(v => v.Id == productVariantId, cancellationToken)
                ?? throw new KeyNotFoundException($"Product variant '{productVariantId}' was not found.");

            if (variant.Inventory is null)
            {
                throw new ValidationException($"Variant '{variant.Sku}' has no inventory record to update.");
            }

            variant.Inventory.Quantity = request.Quantity;
            variant.Inventory.UpdatedAt = DateTime.UtcNow;

            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                // An order (or another change) touched this stock between the read and the save. Not retried: this sets an
                // exact number, and writing it again would silently undo the order that just took stock.
                dbContext.ClearChangeTracker();
                throw new StockConflictException(
                    $"Stock for {variant.Product.Name} ({BuildVariationLabel(variant)}) changed while saving (an order just came in). Reload and try again.");
            }

            return ToDto(variant);
        }

        private static InventoryDto ToDto(ProductVariant variant)
        {
            return new InventoryDto(
                variant.Id,
                variant.Product.Id,
                variant.Product.Name,
                variant.Sku,
                BuildVariationLabel(variant),
                variant.Inventory?.Quantity ?? 0,
                variant.Inventory?.UpdatedAt ?? DateTime.MinValue
            );
        }

        private static string BuildVariationLabel(ProductVariant variant)
        {
            var parts = new[] { variant.Length, variant.Colour, variant.Texture, variant.Size }
                .Where(p => !string.IsNullOrWhiteSpace(p));
            var label = string.Join(" / ", parts);
            return string.IsNullOrEmpty(label) ? variant.Sku : label;
        }
    }
}
