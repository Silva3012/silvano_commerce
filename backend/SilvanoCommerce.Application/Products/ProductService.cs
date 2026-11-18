

using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Products
{
    public class ProductService(IAppDbContext dbContext)
    {
        public async Task<List<ProductDto>> GetAllProductsAsync(CancellationToken cancellationToken)
            => await GetAllProductsAsync(new ProductFilter(), cancellationToken);

        public async Task<List<ProductDto>> GetAllProductsAsync(ProductFilter filter, CancellationToken cancellationToken)
        {
            IQueryable<Product> query = dbContext.Products
                .Include(p => p.Category);

            if (!filter.IncludeInactive)
            {
                query = query.Where(p => p.IsActive && p.Category.IsActive == true);
            }

            if (filter.Category is not null)
            {
                var category = filter.Category.ToLower();
                query = query.Where(p => p.Category.Name.ToLower() == category);
            }

            if (filter.DropId is not null)
            {
                query = query.Where(p => p.DropId == filter.DropId);
            }

            if (filter.MaxPrice is not null)
            {
                query = query.Where(p => p.BasePrice <= filter.MaxPrice);
            }

            if (!filter.HasVariantFilters)
            {
                return await query
                    .Select(p => new ProductDto(
                        p.Id,
                        p.Name,
                        p.Description,
                        p.BasePrice,
                        p.CategoryId,
                        p.Category.Name,
                        p.IsActive,
                        p.ImageUrl,
                        p.Variants.Any(v => v.IsActive && v.Inventory != null && v.Inventory.Quantity > 0),
                        p.DropId
                    )).ToListAsync(cancellationToken);
            }

            // Colour/texture/length matching requires parsing the free-text Length string
            // (e.g. "18\"") on the server, which EF/Npgsql cannot translate to SQL. The
            // product list is small enough at this POC's scale to filter client-side;
            // revisit with a translatable query (e.g. a numeric LengthInches column) if
            // the catalogue grows large enough for this to matter.
            var candidates = await query
                .Include(p => p.Variants)
                    .ThenInclude(v => v.Inventory)
                .ToListAsync(cancellationToken);

            return candidates
                .Where(p => p.Variants.Any(v => v.IsActive && VariantMatches(v, filter)))
                .Select(p => new ProductDto(
                    p.Id,
                    p.Name,
                    p.Description,
                    p.BasePrice,
                    p.CategoryId,
                    p.Category.Name,
                    p.IsActive,
                    p.ImageUrl,
                    p.Variants.Any(v => v.IsActive && v.Inventory is { Quantity: > 0 }),
                    p.DropId
                ))
                .ToList();
        }

        private static bool VariantMatches(ProductVariant variant, ProductFilter filter)
        {
            if (filter.Colour is not null && !string.Equals(variant.Colour, filter.Colour, StringComparison.OrdinalIgnoreCase))
                return false;

            if (filter.Texture is not null && !string.Equals(variant.Texture, filter.Texture, StringComparison.OrdinalIgnoreCase))
                return false;

            if (filter.Size is not null && !string.Equals(variant.Size, filter.Size, StringComparison.OrdinalIgnoreCase))
                return false;

            if (filter.MinLength is not null || filter.MaxLength is not null)
            {
                var length = TryParseLeadingNumber(variant.Length);
                if (length is null)
                    return false;

                if (filter.MinLength is not null && length < filter.MinLength)
                    return false;

                if (filter.MaxLength is not null && length > filter.MaxLength)
                    return false;
            }

            return true;
        }

        private static decimal? TryParseLeadingNumber(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;

            var digits = new string(text.TakeWhile(c => char.IsDigit(c) || c == '.').ToArray());
            return decimal.TryParse(digits, out var value) ? value : null;
        }

        public async Task<List<ProductDetailDto>> GetCandidateProductsAsync(Guid excludeProductId, CancellationToken cancellationToken = default)
        {
            return await dbContext.Products
                .Where(p => p.Id != excludeProductId && p.IsActive && p.Category.IsActive == true)
                .Include(p => p.Category)
                .Select(p => new ProductDetailDto(
                    p.Id,
                    p.Name,
                    p.Description,
                    p.BasePrice,
                    p.CategoryId,
                    p.Category.Name,
                    p.IsActive,
                    p.ImageUrl,
                    p.Variants
                        .Where(v => v.IsActive)
                        .Select(v => new ProductVariantDto(
                            v.Id,
                            v.Sku,
                            v.Length,
                            v.Colour,
                            v.Texture,
                            v.Size,
                            v.Price,
                            v.IsActive,
                            v.Inventory != null ? v.Inventory.Quantity : 0
                        )).ToList()
                )).ToListAsync(cancellationToken);
        }

        // includeInactive is for admin callers: without it, a product that isn't visible on the
        // storefront (itself inactive, or in an inactive category) returns null, and only active
        // variants are listed.
        public async Task<ProductDetailDto?> GetProductByIdAsync(Guid id, bool includeInactive = false, CancellationToken cancellationToken = default)
        {
            return await dbContext.Products
                .Where(p => p.Id == id)
                .Where(p => includeInactive || (p.IsActive && p.Category.IsActive == true))
                .Include(p => p.Category)
                .Select(p => new ProductDetailDto(
                    p.Id,
                    p.Name,
                    p.Description,
                    p.BasePrice,
                    p.CategoryId,
                    p.Category.Name,
                    p.IsActive,
                    p.ImageUrl,
                    p.Variants
                        .Where(v => includeInactive || v.IsActive)
                        .Select(v => new ProductVariantDto(
                            v.Id,
                            v.Sku,
                            v.Length,
                            v.Colour,
                            v.Texture,
                            v.Size,
                            v.Price,
                            v.IsActive,
                            v.Inventory != null ? v.Inventory.Quantity : 0
                        )).ToList(),
                    p.Drop == null ? null : new ProductDropDto(p.Drop.Id, p.Drop.Name, p.Drop.StartsAt, p.Drop.Location)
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

            return new ProductDto(product.Id, product.Name, product.Description, product.BasePrice, product.CategoryId, category.Name, product.IsActive, product.ImageUrl, IsAvailable: false, DropId: product.DropId);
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

            var isAvailable = await dbContext.ProductVariants
                .AnyAsync(v => v.ProductId == product.Id && v.IsActive && v.Inventory != null && v.Inventory.Quantity > 0, cancellationToken);

            return new ProductDto(product.Id, product.Name, product.Description, product.BasePrice, product.CategoryId, category.Name, product.IsActive, product.ImageUrl, isAvailable, product.DropId);
        }

        public async Task DeactivateProductAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var product = await dbContext.Products.SingleOrDefaultAsync(p => p.Id == id, cancellationToken)
                ?? throw new KeyNotFoundException($"Product '{id}' was not found.");

            product.IsActive = false;
            product.UpdatedAt = DateTime.UtcNow;

            await dbContext.SaveChangesAsync(cancellationToken);
        }

        public async Task ReactivateProductAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var product = await dbContext.Products
                .Include(p => p.Category)
                .SingleOrDefaultAsync(p => p.Id == id, cancellationToken)
                ?? throw new KeyNotFoundException($"Product '{id}' was not found.");

            // Same rule as create/update: a product can only be active in an active category.
            if (product.Category.IsActive != true)
            {
                throw new ValidationException(
                    $"'{product.Name}' can't be reactivated while its category '{product.Category.Name}' is inactive. Reactivate the category first.");
            }

            product.IsActive = true;
            product.UpdatedAt = DateTime.UtcNow;

            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}