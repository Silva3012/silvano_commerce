using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Customers;
using SilvanoCommerce.Application.Products;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Drops;

/// <summary>
/// A drop. In admin, <c>ProductCount</c> counts all its products, hidden ones included; on the storefront list it counts
/// only the ones on sale, and <c>ImageUrl</c> is the photo of one of them (the cheapest with a photo), for its card.
/// </summary>
public record DropDto(Guid Id, string Name, string? Description, DateTime? StartsAt, string? Location, int ProductCount, string? ImageUrl = null);

/// <summary>A drop and its products: only those shown on the storefront, unless an admin asks for all.</summary>
public record DropDetailDto(DropDto Drop, List<ProductDto> Products);

public record SaveDropRequest(
    [Required, MaxLength(DropService.MaxNameLength)] string Name,
    [MaxLength(DropService.MaxDescriptionLength)] string? Description,
    DateTime? StartsAt,
    [MaxLength(DropService.MaxLocationLength)] string? Location);

public record SetDropProductsRequest(List<Guid> ProductIds);

/// <summary>
/// Someone who bought from a drop: their completed orders that include at least one of its products, and what they
/// spent on its products. Marketing consent is the customer's store-wide consent.
/// </summary>
public record DropBuyerDto(
    Guid CustomerId,
    string Name,
    string Email,
    int OrderCount,
    decimal Spent,
    DateTime LastOrderAt,
    DateTime? MarketingConsentAt);

/// <summary>
/// The store's drops (an event, a launch, a collection) and the people who bought from them. Every query goes through
/// the store filter, so a store only ever sees its own drops, products and buyers.
/// </summary>
public class DropService(IAppDbContext dbContext, ProductService products, TimeProvider? clock = null)
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public const int MaxNameLength = 200;
    public const int MaxDescriptionLength = 2000;
    public const int MaxLocationLength = 200;

    /// <summary>All the store's drops, most recent date first; undated drops by when they were created.</summary>
    public async Task<List<DropDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var drops = await Dtos(dbContext.Drops.AsNoTracking()).ToListAsync(cancellationToken);
        return drops.OrderByDescending(d => d.StartsAt ?? DateTime.MinValue).ThenBy(d => d.Name).ToList();
    }

    /// <summary>
    /// The drops a shopper can see: only those with at least one product on sale (the product and its category both
    /// active), so an empty or fully hidden drop never shows. Upcoming drops come first, soonest first; then undated
    /// ones by name; then past ones, most recent first.
    /// </summary>
    public async Task<List<DropDto>> ListVisibleAsync(CancellationToken cancellationToken = default)
    {
        var drops = await dbContext.Drops.AsNoTracking()
            .Where(d => d.Products.Any(p => p.IsActive && p.Category.IsActive == true))
            .Select(d => new DropDto(
                d.Id,
                d.Name,
                d.Description,
                d.StartsAt,
                d.Location,
                d.Products.Count(p => p.IsActive && p.Category.IsActive == true),
                d.Products
                    .Where(p => p.IsActive && p.Category.IsActive == true && p.ImageUrl != null)
                    .OrderBy(p => p.BasePrice)
                    .Select(p => p.ImageUrl)
                    .FirstOrDefault()))
            .ToListAsync(cancellationToken);

        var now = _clock.GetUtcNow().UtcDateTime;
        var upcoming = drops.Where(d => d.StartsAt >= now).OrderBy(d => d.StartsAt).ThenBy(d => d.Name);
        var undated = drops.Where(d => d.StartsAt is null).OrderBy(d => d.Name);
        var past = drops.Where(d => d.StartsAt < now).OrderByDescending(d => d.StartsAt).ThenBy(d => d.Name);
        return [.. upcoming, .. undated, .. past];
    }

    /// <summary>The drop and its products, or null if it isn't this store's.</summary>
    public async Task<DropDetailDto?> GetAsync(Guid id, bool includeHidden = false, CancellationToken cancellationToken = default)
    {
        var drop = await Dtos(dbContext.Drops.AsNoTracking().Where(d => d.Id == id)).SingleOrDefaultAsync(cancellationToken);
        if (drop is null) return null;
        var dropProducts = await products.GetAllProductsAsync(new ProductFilter(IncludeInactive: includeHidden, DropId: id), cancellationToken);
        return new DropDetailDto(drop, dropProducts.OrderBy(p => p.BasePrice).ThenBy(p => p.Name).ToList());
    }

    public async Task<DropDto> CreateAsync(SaveDropRequest request, CancellationToken cancellationToken = default)
    {
        var drop = new Drop { Id = Guid.NewGuid() };
        Apply(drop, request);
        dbContext.Drops.Add(drop);
        await dbContext.SaveChangesAsync(cancellationToken);
        return new DropDto(drop.Id, drop.Name, drop.Description, drop.StartsAt, drop.Location, 0);
    }

    public async Task<DropDto> UpdateAsync(Guid id, SaveDropRequest request, CancellationToken cancellationToken = default)
    {
        var drop = await FindAsync(id, cancellationToken);
        Apply(drop, request);
        drop.UpdatedAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        return await Dtos(dbContext.Drops.AsNoTracking().Where(d => d.Id == id)).SingleAsync(cancellationToken);
    }

    /// <summary>
    /// Deletes the drop. Its products and their orders stay; they're just no longer grouped, so the drop's buyer list
    /// goes with it (the customers themselves stay on the Customers page).
    /// </summary>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var drop = await dbContext.Drops.Include(d => d.Products).SingleOrDefaultAsync(d => d.Id == id, cancellationToken)
            ?? throw new KeyNotFoundException();
        foreach (var product in drop.Products)
        {
            product.DropId = null;
        }
        dbContext.Drops.Remove(drop);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Makes exactly these products the drop's products. A product can only be in one drop, so one that was in another
    /// drop moves to this one. Every id must be one of the store's products.
    /// </summary>
    public async Task SetProductsAsync(Guid id, SetDropProductsRequest request, CancellationToken cancellationToken = default)
    {
        await FindAsync(id, cancellationToken);
        var ids = (request.ProductIds ?? []).Distinct().ToList();

        var chosen = await dbContext.Products.Where(p => ids.Contains(p.Id)).ToListAsync(cancellationToken);
        if (chosen.Count != ids.Count)
            throw new ValidationException("One or more of those products aren't in this store.");

        var current = await dbContext.Products.Where(p => p.DropId == id && !ids.Contains(p.Id)).ToListAsync(cancellationToken);
        foreach (var product in current)
        {
            product.DropId = null;
        }
        foreach (var product in chosen)
        {
            product.DropId = id;
        }
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Everyone with a completed order (not cancelled, not still waiting for payment) that includes one of the drop's
    /// products, most recent first. "Spent" counts only the drop's products in those orders.
    /// </summary>
    public async Task<List<DropBuyerDto>> GetBuyersAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await FindAsync(id, cancellationToken);

        var lines = await dbContext.OrderItems.AsNoTracking()
            .Where(i => i.ProductVariant.Product.DropId == id
                && i.Order.Status != OrderStatus.Cancelled
                && i.Order.PaymentStatus != PaymentStatus.AwaitingPayment)
            .Select(i => new { i.Order.CustomerId, i.OrderId, i.Order.CreatedAt, i.Subtotal })
            .ToListAsync(cancellationToken);

        var customerIds = lines.Select(l => l.CustomerId).Distinct().ToList();
        var customers = await dbContext.Customers.AsNoTracking()
            .Where(c => customerIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        return lines
            .GroupBy(l => l.CustomerId)
            .Select(g => new DropBuyerDto(
                g.Key,
                customers[g.Key].Name,
                customers[g.Key].Email,
                g.Select(l => l.OrderId).Distinct().Count(),
                g.Sum(l => l.Subtotal),
                g.Max(l => l.CreatedAt),
                customers[g.Key].MarketingConsentAt))
            .OrderByDescending(b => b.LastOrderAt)
            .ToList();
    }

    /// <summary>The drop's buyers who agreed to marketing, as the same CSV as the store-wide marketing list.</summary>
    public async Task<string> ExportMarketingListAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var buyers = await GetBuyersAsync(id, cancellationToken);
        return MarketingListCsv.Build(buyers
            .Where(b => b.MarketingConsentAt is not null)
            .OrderBy(b => b.Email)
            .Select(b => new MarketingListRow(b.Name, b.Email, b.MarketingConsentAt!.Value)));
    }

    private async Task<Drop> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await dbContext.Drops.SingleOrDefaultAsync(d => d.Id == id, cancellationToken) ?? throw new KeyNotFoundException();

    private static void Apply(Drop drop, SaveDropRequest request)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrEmpty(name)) throw new ValidationException("Give the drop a name.");
        if (name.Length > MaxNameLength) throw new ValidationException($"The name can be at most {MaxNameLength} characters.");

        var description = Blank(request.Description);
        if (description?.Length > MaxDescriptionLength)
            throw new ValidationException($"The description can be at most {MaxDescriptionLength} characters.");
        var location = Blank(request.Location);
        if (location?.Length > MaxLocationLength)
            throw new ValidationException($"The place can be at most {MaxLocationLength} characters.");

        drop.Name = name;
        drop.Description = description;
        drop.Location = location;
        drop.StartsAt = request.StartsAt is { } startsAt ? AsUtc(startsAt) : null;
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>Clients send UTC (an ISO time ending in Z); a time without a zone is taken as UTC too.</summary>
    private static DateTime AsUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
    };

    private static IQueryable<DropDto> Dtos(IQueryable<Drop> drops) =>
        drops.Select(d => new DropDto(d.Id, d.Name, d.Description, d.StartsAt, d.Location, d.Products.Count, null));
}
