using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Settings;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.StorePolicies;

/// <summary>
/// A store's published policies. Every query goes through the store filter, so a store only sees and changes its own.
/// </summary>
public class StorePolicyService(IAppDbContext dbContext, StoreSettingsService storeSettings, ITenantContext tenant)
{
    public const int MaxBodyLength = 20_000;

    /// <summary>The published policies, in a fixed order (privacy, returns, terms).</summary>
    public async Task<List<StorePolicySummary>> ListAsync(CancellationToken cancellationToken = default)
    {
        var policies = await dbContext.StorePolicies.AsNoTracking().ToListAsync(cancellationToken);
        return policies
            .OrderBy(p => p.Kind)
            .Select(p => new StorePolicySummary(StorePolicyKinds.Slug(p.Kind), StorePolicyKinds.Title(p.Kind), p.UpdatedAt))
            .ToList();
    }

    /// <summary>The published policy, or null if the store hasn't published one of that kind.</summary>
    public async Task<StorePolicyDto?> GetAsync(StorePolicyKind kind, CancellationToken cancellationToken = default)
    {
        var policy = await dbContext.StorePolicies.AsNoTracking().SingleOrDefaultAsync(p => p.Kind == kind, cancellationToken);
        return policy is null ? null : ToDto(policy);
    }

    /// <summary>Publishes the policy, or replaces the published text.</summary>
    public async Task<StorePolicyDto> SaveAsync(StorePolicyKind kind, SaveStorePolicyRequest request, CancellationToken cancellationToken = default)
    {
        // Normalise line endings so the length limit and the stored text don't depend on the browser.
        var body = (request.Body ?? string.Empty).Replace("\r\n", "\n").Trim();
        if (body.Length == 0)
            throw new ValidationException("Write the policy before publishing it, or remove it instead.");
        if (body.Length > MaxBodyLength)
            throw new ValidationException($"A policy can be at most {MaxBodyLength:N0} characters.");

        var policy = await dbContext.StorePolicies.SingleOrDefaultAsync(p => p.Kind == kind, cancellationToken);
        if (policy is null)
        {
            policy = new StorePolicy { Id = Guid.NewGuid(), Kind = kind };
            dbContext.StorePolicies.Add(policy);
        }
        policy.Body = body;
        policy.UpdatedAt = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);
        return ToDto(policy);
    }

    /// <summary>Unpublishes the policy. Nothing happens if there isn't one.</summary>
    public async Task DeleteAsync(StorePolicyKind kind, CancellationToken cancellationToken = default)
    {
        var policy = await dbContext.StorePolicies.SingleOrDefaultAsync(p => p.Kind == kind, cancellationToken);
        if (policy is null) return;
        dbContext.StorePolicies.Remove(policy);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>A starting point for the owner to edit, filled in with the store's name and contact details.</summary>
    public async Task<StorePolicyTemplate> GetTemplateAsync(StorePolicyKind kind, CancellationToken cancellationToken = default)
    {
        var settings = await storeSettings.GetAsync(cancellationToken);
        // A store that never set its name has the platform's default one ("Silvano Commerce"); the policy must name the
        // store itself as the seller, never the platform, so it falls back to the name the store signed up with.
        var storeName = settings.StoreName != StoreSettingsService.Defaults.StoreName
            ? settings.StoreName
            : await dbContext.Stores.Where(s => s.Id == tenant.StoreId).Select(s => s.Name).SingleAsync(cancellationToken);
        return new StorePolicyTemplate(
            StorePolicyKinds.Slug(kind), StorePolicyKinds.Title(kind),
            StorePolicyTemplates.Build(kind, storeName, settings.Contact));
    }

    private static StorePolicyDto ToDto(StorePolicy p) =>
        new(StorePolicyKinds.Slug(p.Kind), StorePolicyKinds.Title(p.Kind), p.Body, p.UpdatedAt);
}
