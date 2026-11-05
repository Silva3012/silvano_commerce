using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Auth;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Tokens;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Accounts;

/// <summary>
/// Store staff account recovery and onboarding by emailed link: forgot/reset password and accepting
/// a staff invite. Runs inside a store (the request's X-Store), and only honours links for that store.
/// </summary>
public class AccountService(
    IAppDbContext db,
    ITenantContext tenant,
    IPasswordHasher passwordHasher,
    OneTimeTokenService tokens,
    IEmailSender email,
    IAccountLinks links,
    AuthService auth,
    ILogger<AccountService> logger)
{
    /// <summary>
    /// Emails a reset link if the address belongs to someone in this store. Always completes the same
    /// way, so the response never reveals whether an address has an account.
    /// </summary>
    public async Task RequestPasswordResetAsync(string emailAddress, CancellationToken cancellationToken = default)
    {
        var normalised = (emailAddress ?? string.Empty).Trim().ToLowerInvariant();
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == normalised, cancellationToken);
        if (user is null)
        {
            return;
        }

        var store = await CurrentStoreAsync(cancellationToken);
        var token = await tokens.IssueAsync(
            store.Id, OneTimeTokenPurpose.AdminPasswordReset, user.Id, AccountTokenLifetimes.PasswordReset, cancellationToken);
        try
        {
            await email.SendAsync(AccountEmails.PasswordReset(user.Email, store.Name, links.PasswordReset(store.Slug, token)), cancellationToken);
        }
        catch (EmailUnavailableException ex)
        {
            // Reporting the failure would reveal that this address has an account.
            logger.LogWarning(ex, "Password reset email for a user in store {StoreId} could not be sent", store.Id);
        }
    }

    /// <summary>Sets a new password from a reset link. False when the link is invalid, expired, used, or for another store.</summary>
    public async Task<bool> ResetPasswordAsync(string token, string newPassword, CancellationToken cancellationToken = default)
    {
        PasswordRules.Validate(newPassword);
        var user = await RedeemForUserAsync(OneTimeTokenPurpose.AdminPasswordReset, token, cancellationToken);
        if (user is null)
        {
            return false;
        }
        user.PasswordHash = passwordHasher.Hash(newPassword);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>Accepts a staff invite by setting a password, and signs the new staff member in. Null for a bad link.</summary>
    public async Task<LoginResponse?> AcceptInviteAsync(string token, string password, CancellationToken cancellationToken = default)
    {
        PasswordRules.Validate(password);
        var user = await RedeemForUserAsync(OneTimeTokenPurpose.StaffInvite, token, cancellationToken);
        if (user is null)
        {
            return null;
        }
        user.PasswordHash = passwordHasher.Hash(password);
        await db.SaveChangesAsync(cancellationToken);
        return auth.SignIn(user);
    }

    private async Task<User?> RedeemForUserAsync(OneTimeTokenPurpose purpose, string token, CancellationToken cancellationToken)
    {
        var storeId = tenant.StoreId ?? throw new InvalidOperationException("No store is set for this request.");
        var redeemed = await tokens.RedeemAsync(purpose, token, storeId, cancellationToken);
        // The user can have been removed from the team after the link was sent.
        return redeemed is null
            ? null
            : await db.Users.SingleOrDefaultAsync(u => u.Id == redeemed.SubjectId, cancellationToken);
    }

    private async Task<Store> CurrentStoreAsync(CancellationToken cancellationToken)
    {
        var storeId = tenant.StoreId ?? throw new InvalidOperationException("No store is set for this request.");
        return await db.Stores.SingleAsync(s => s.Id == storeId, cancellationToken);
    }
}
