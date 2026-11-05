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
    /// Creates a token and returns the raw value to put in the link. Any earlier unused token for the
    /// same purpose and subject stops working, so only the most recent email's link is valid.
    /// </summary>
    public async Task<string> IssueAsync(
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
        await db.SaveChangesAsync(cancellationToken);
        return raw;
    }

    /// <summary>
    /// Marks the token used and returns who it was for, or null when it doesn't exist, is for a
    /// different purpose, has expired, or was already used. Callers shouldn't tell these apart to
    /// the user ("this link is invalid or has expired").
    /// </summary>
    public async Task<RedeemedToken?> RedeemAsync(
        OneTimeTokenPurpose purpose, string rawToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return null;
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var hash = Hash(rawToken);
        var token = await db.OneTimeTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (token is null || token.Purpose != purpose || token.UsedAt is not null || token.ExpiresAt <= now)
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
