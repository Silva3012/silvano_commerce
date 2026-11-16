using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Accounts;
using SilvanoCommerce.Application.Auth;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Settings;
using SilvanoCommerce.Application.Tokens;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Stores;

/// <summary>
/// Self-service store signup. A new store starts PendingVerification (its storefront 404s) and opens
/// when the owner clicks the emailed link, which also signs them in.
/// </summary>
public partial class StoreSignupService(
    IAppDbContext db,
    ITenantContext tenant,
    IPasswordHasher passwordHasher,
    OneTimeTokenService tokens,
    IEmailSender email,
    IAccountLinks links,
    AuthService auth)
{
    public const int SlugMinLength = 3;
    public const int SlugMaxLength = 63;

    // Lowercase letters and digits, single hyphens between them: it becomes part of every store URL.
    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex SlugPattern();

    public async Task<SlugAvailability> CheckSlugAsync(string slug, CancellationToken cancellationToken = default)
    {
        var problem = SlugProblem(Normalise(slug));
        if (problem is not null)
        {
            return new SlugAvailability(false, problem);
        }
        return await db.Stores.AnyAsync(s => s.Slug == Normalise(slug), cancellationToken)
            ? new SlugAvailability(false, "That address is already taken.")
            : new SlugAvailability(true, null);
    }

    /// <summary>
    /// Creates the store, its owner and its settings, and emails the verification link. If the email
    /// can't be sent, nothing is kept, so the address isn't left reserved by a store nobody can open.
    /// </summary>
    public async Task<StoreSignupResult> SignUpAsync(StoreSignupRequest request, CancellationToken cancellationToken = default)
    {
        var storeName = request.StoreName.Trim();
        var slug = Normalise(request.Slug);
        var ownerEmail = request.Email.Trim().ToLowerInvariant();
        if (storeName.Length == 0)
        {
            throw new ValidationException("Store name is required.");
        }
        var availability = await CheckSlugAsync(slug, cancellationToken);
        if (!availability.Available)
        {
            throw new ValidationException(availability.Reason);
        }
        PasswordRules.Validate(request.Password);

        var store = new Store { Id = Guid.NewGuid(), Slug = slug, Name = storeName, Status = StoreStatus.PendingVerification };
        // Signup runs on a platform route with no store yet; everything created next belongs to the new one.
        tenant.SetStore(store.Id);

        var owner = new User
        {
            Id = Guid.NewGuid(),
            StoreId = store.Id,
            Email = ownerEmail,
            PasswordHash = passwordHasher.Hash(request.Password),
            Role = UserRole.Owner,
        };
        var defaults = StoreSettingsService.Defaults;
        var settings = new StoreSettings
        {
            Id = Guid.NewGuid(),
            StoreId = store.Id,
            StoreName = storeName,
            HeroEyebrow = defaults.HeroEyebrow,
            HeroHeadline = defaults.HeroHeadline,
            HeroSubtext = defaults.HeroSubtext,
            SearchPlaceholder = defaults.SearchPlaceholder,
            BusinessDescription = defaults.BusinessDescription,
        };
        db.Stores.Add(store);
        db.Users.Add(owner);
        db.StoreSettings.Add(settings);
        var token = await tokens.AddAsync(
            store.Id, OneTimeTokenPurpose.StoreOwnerEmailVerification, owner.Id, AccountTokenLifetimes.StoreVerification, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        try
        {
            await email.SendAsync(AccountEmails.VerifyNewStore(ownerEmail, storeName, links.StoreVerification(token)), cancellationToken);
        }
        catch (EmailUnavailableException)
        {
            var tokenRows = await db.OneTimeTokens.Where(t => t.StoreId == store.Id).ToListAsync(CancellationToken.None);
            db.OneTimeTokens.RemoveRange(tokenRows);
            db.StoreSettings.Remove(settings);
            db.Users.Remove(owner);
            db.Stores.Remove(store);
            await db.SaveChangesAsync(CancellationToken.None);
            throw;
        }

        return new StoreSignupResult(slug);
    }

    /// <summary>
    /// Emails a new confirmation link when the store is still waiting for confirmation and the email is its owner's.
    /// Otherwise does nothing, and the caller can't tell which happened, so it can't be used to find out which
    /// addresses own which stores. The new link replaces the old one and is valid for another 24 hours (the
    /// abandoned-signup cleanup leaves a store alone while it has a valid link). The new link is only saved once
    /// the email has gone, so a failed send leaves the earlier link working.
    /// </summary>
    public async Task ResendVerificationAsync(ResendStoreVerificationRequest request, CancellationToken cancellationToken = default)
    {
        var slug = Normalise(request.Slug);
        var ownerEmail = (request.Email ?? string.Empty).Trim().ToLowerInvariant();

        var store = await db.Stores.SingleOrDefaultAsync(s => s.Slug == slug, cancellationToken);
        if (store is null || store.Status != StoreStatus.PendingVerification)
        {
            return;
        }

        tenant.SetStore(store.Id);
        var owner = await db.Users.SingleOrDefaultAsync(
            u => u.StoreId == store.Id && u.Role == UserRole.Owner && u.Email == ownerEmail, cancellationToken);
        if (owner is null)
        {
            return;
        }

        var token = await tokens.AddAsync(
            store.Id, OneTimeTokenPurpose.StoreOwnerEmailVerification, owner.Id, AccountTokenLifetimes.StoreVerification, cancellationToken);
        await email.SendAsync(AccountEmails.VerifyNewStore(ownerEmail, store.Name, links.StoreVerification(token)), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Opens the store and signs its owner in, or returns null for an invalid/expired/used link.</summary>
    public async Task<StoreVerified?> VerifyAsync(string token, CancellationToken cancellationToken = default)
    {
        var redeemed = await tokens.RedeemAsync(OneTimeTokenPurpose.StoreOwnerEmailVerification, token, cancellationToken: cancellationToken);
        if (redeemed is null)
        {
            return null;
        }

        tenant.SetStore(redeemed.StoreId);
        var store = await db.Stores.SingleAsync(s => s.Id == redeemed.StoreId, cancellationToken);
        var owner = await db.Users.SingleAsync(u => u.Id == redeemed.SubjectId, cancellationToken);
        store.Status = StoreStatus.Active;
        await db.SaveChangesAsync(cancellationToken);

        return new StoreVerified(store.Slug, auth.SignIn(owner));
    }

    private static string Normalise(string slug) => (slug ?? string.Empty).Trim().ToLowerInvariant();

    private static string? SlugProblem(string slug)
    {
        if (slug.Length < SlugMinLength || slug.Length > SlugMaxLength)
        {
            return $"The store address must be {SlugMinLength}-{SlugMaxLength} characters.";
        }
        return SlugPattern().IsMatch(slug)
            ? null
            : "Use lowercase letters, numbers and single hyphens only (for example crumb-and-co).";
    }
}
