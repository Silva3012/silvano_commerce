using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Tokens;

/// <summary>Who a redeemed token was issued for.</summary>
public record RedeemedToken(Guid StoreId, Guid SubjectId);

/// <summary>
/// Issues and redeems the single-use secrets carried by emailed links. The raw token only ever
/// exists in the link; the database keeps its SHA-256 hash.
/// </summary>
public class OneTimeTokenService(IAppDbContext db, TimeProvider clock)
{
    /// <summary>
    /// Creates a token, saves it, and returns the raw value to put in the link. Any earlier unused
    /// token for the same purpose and subject stops working, so only the most recent email's link is valid.
    /// </summary>
    public async Task<string> IssueAsync(
        Guid storeId, OneTimeTokenPurpose purpose, Guid subjectId, TimeSpan lifetime, CancellationToken cancellationToken = default)
    {
        var raw = await AddAsync(storeId, purpose, subjectId, lifetime, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return raw;
    }

    /// <summary>
    /// Like <see cref="IssueAsync"/> but leaves saving to the caller, so the token can be saved in the
    /// same unit of work as the rows it belongs to (e.g. a new store and its owner).
    /// </summary>
    public async Task<string> AddAsync(
        Guid storeId, OneTimeTokenPurpose purpose, Guid subjectId, TimeSpan lifetime, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;

        var previous = await db.OneTimeTokens
            .Where(t => t.Purpose == purpose && t.SubjectId == subjectId && t.UsedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var token in previous)
        {
            token.UsedAt = now;
        }

        var raw = Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        db.OneTimeTokens.Add(new OneTimeToken
        {
            Id = Guid.NewGuid(),
            StoreId = storeId,
            Purpose = purpose,
            SubjectId = subjectId,
            TokenHash = Hash(raw),
            CreatedAt = now,
            ExpiresAt = now.Add(lifetime),
        });
        return raw;
    }

    /// <summary>
    /// Marks the token used and returns who it was for, or null when it doesn't exist, is for a
    /// different purpose, belongs to a store other than <paramref name="expectedStoreId"/> (when given),
    /// has expired, or was already used. A failed check leaves the token untouched. Callers shouldn't
    /// tell these cases apart to the user ("this link is invalid or has expired").
    /// </summary>
    public async Task<RedeemedToken?> RedeemAsync(
        OneTimeTokenPurpose purpose, string rawToken, Guid? expectedStoreId = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return null;
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var hash = Hash(rawToken);
        var token = await db.OneTimeTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (token is null
            || token.Purpose != purpose
            || (expectedStoreId is not null && token.StoreId != expectedStoreId)
            || token.UsedAt is not null
            || token.ExpiresAt <= now)
        {
            return null;
        }

        token.UsedAt = now;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone redeemed the same link between our read and our save.
            return null;
        }
        return new RedeemedToken(token.StoreId, token.SubjectId);
    }

    private static string Hash(string rawToken) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
