using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Accounts;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Stores;

/// <summary>
/// Frees the addresses held by signups nobody confirmed. A store stays PendingVerification until its
/// owner uses the emailed link; once that link has expired (and any resent one too), the store can never
/// open, so it's deleted along with its owner, settings and links.
/// </summary>
public class AbandonedSignupService(IAppDbContext db, ITenantContext tenant, TimeProvider clock)
{
    /// <summary>Pending stores whose verification link has expired. Platform-wide (Stores aren't store-filtered).</summary>
    public async Task<List<Guid>> FindAbandonedAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var cutoff = now - AccountTokenLifetimes.StoreVerification;
        return await db.Stores
            .Where(s => s.Status == StoreStatus.PendingVerification && s.CreatedAt <= cutoff)
            .Where(s => !db.OneTimeTokens.Any(t => t.StoreId == s.Id && t.Purpose == OneTimeTokenPurpose.StoreOwnerEmailVerification
                && t.UsedAt == null && t.ExpiresAt > now))
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Deletes one abandoned store. Runs with the request's store set to that store, so the store-owned
    /// rows are visible and the DbContext's cross-store guard allows deleting them. Returns false (and
    /// deletes nothing) if the store is no longer abandoned, or holds anything a signup alone can't create.
    /// </summary>
    public async Task<bool> DeleteAsync(Guid storeId, CancellationToken cancellationToken = default)
    {
        if (tenant.StoreId != storeId)
        {
            throw new InvalidOperationException("Set the current store to the store being deleted first.");
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var cutoff = now - AccountTokenLifetimes.StoreVerification;
        var store = await db.Stores.SingleOrDefaultAsync(s => s.Id == storeId, cancellationToken);
        if (store is null || store.Status != StoreStatus.PendingVerification || store.CreatedAt > cutoff)
        {
            return false;
        }

        // A resent confirmation link that still works keeps the signup alive.
        if (await db.OneTimeTokens.AnyAsync(t => t.StoreId == storeId && t.Purpose == OneTimeTokenPurpose.StoreOwnerEmailVerification
                && t.UsedAt == null && t.ExpiresAt > now, cancellationToken))
        {
            return false;
        }

        // A pending store's storefront and API are closed, so nothing but its owner, settings and links
        // can exist. If anything else does, leave it for a person to look at rather than delete data.
        // Every query also names the store explicitly, on top of the store filter, because this deletes.
        if (await db.Categories.AnyAsync(c => c.StoreId == storeId, cancellationToken)
            || await db.Products.AnyAsync(p => p.StoreId == storeId, cancellationToken)
            || await db.Customers.AnyAsync(c => c.StoreId == storeId, cancellationToken)
            || await db.Orders.AnyAsync(o => o.StoreId == storeId, cancellationToken))
        {
            return false;
        }

        db.OneTimeTokens.RemoveRange(await db.OneTimeTokens.Where(t => t.StoreId == storeId).ToListAsync(cancellationToken));
        db.StoreSettings.RemoveRange(await db.StoreSettings.Where(s => s.StoreId == storeId).ToListAsync(cancellationToken));
        db.Users.RemoveRange(await db.Users.Where(u => u.StoreId == storeId).ToListAsync(cancellationToken));
        db.Stores.Remove(store);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
