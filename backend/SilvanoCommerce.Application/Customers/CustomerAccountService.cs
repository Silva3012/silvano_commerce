using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Accounts;
using SilvanoCommerce.Application.Auth;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Tokens;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Customers;

/// <summary>
/// Optional shopper accounts, one per store. Guest checkout is unaffected: every order already
/// creates or reuses a <see cref="Customer"/> by email, and an account is that same row with a password.
/// A password can only be set through an emailed link, so an account (and the order history that
/// comes with it) is only ever opened by someone who controls the email address.
/// </summary>
public class CustomerAccountService(
    IAppDbContext db,
    ITenantContext tenant,
    IPasswordHasher passwordHasher,
    ITokenGenerator tokenGenerator,
    OneTimeTokenService tokens,
    IEmailSender email,
    IAccountLinks links,
    TimeProvider clock,
    ILogger<CustomerAccountService> logger)
{
    /// <summary>
    /// Starts registration by emailing a link to choose a password. Completes the same way whether the
    /// address is new, a past guest, or already has an account (that case gets a sign-in reminder with
    /// a reset link instead), so the response never reveals who shops here.
    /// </summary>
    public async Task RegisterAsync(CustomerRegistrationRequest request, CancellationToken cancellationToken = default)
    {
        var name = request.Name.Trim();
        var address = request.Email.Trim().ToLowerInvariant();
        var store = await CurrentStoreAsync(cancellationToken);
        var customer = await FindByEmailAsync(address, cancellationToken);

        EmailMessage message;
        if (customer is { PasswordHash: not null })
        {
            var resetToken = await tokens.IssueAsync(
                store.Id, OneTimeTokenPurpose.CustomerPasswordReset, customer.Id, AccountTokenLifetimes.PasswordReset, cancellationToken);
            message = AccountEmails.CustomerAccountExists(customer.Email, store.Name, links.CustomerPasswordReset(store.Slug, resetToken));
        }
        else
        {
            if (customer is null)
            {
                customer = new Customer { Id = Guid.NewGuid(), Name = name, Email = address };
                db.Customers.Add(customer);
            }
            var token = await tokens.AddAsync(
                store.Id, OneTimeTokenPurpose.CustomerEmailVerification, customer.Id, AccountTokenLifetimes.CustomerSetPassword, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            message = AccountEmails.CustomerSetPassword(customer.Email, store.Name, links.CustomerSetPassword(store.Slug, token));
        }

        await SendQuietlyAsync(message, store.Id, cancellationToken);
    }

    /// <summary>Finishes registration from the emailed link and signs the customer in. Null for a bad link.</summary>
    public async Task<LoginResponse?> SetPasswordAsync(string token, string password, CancellationToken cancellationToken = default)
    {
        PasswordRules.Validate(password);
        var customer = await RedeemForCustomerAsync(OneTimeTokenPurpose.CustomerEmailVerification, token, cancellationToken);
        if (customer is null)
        {
            return null;
        }
        customer.PasswordHash = passwordHasher.Hash(password);
        customer.EmailVerifiedAt ??= clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(cancellationToken);
        return SignIn(customer);
    }

    /// <summary>Null for any failure (unknown email, guest without a password, wrong password).</summary>
    public async Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var customer = await FindByEmailAsync(request.Email.Trim().ToLowerInvariant(), cancellationToken);
        return customer is null || !passwordHasher.Verify(customer.PasswordHash, request.Password)
            ? null
            : SignIn(customer);
    }

    /// <summary>Emails a reset link to account holders only. Always completes the same way.</summary>
    public async Task RequestPasswordResetAsync(string emailAddress, CancellationToken cancellationToken = default)
    {
        var customer = await FindByEmailAsync((emailAddress ?? string.Empty).Trim().ToLowerInvariant(), cancellationToken);
        if (customer is not { PasswordHash: not null })
        {
            return;
        }

        var store = await CurrentStoreAsync(cancellationToken);
        var token = await tokens.IssueAsync(
            store.Id, OneTimeTokenPurpose.CustomerPasswordReset, customer.Id, AccountTokenLifetimes.PasswordReset, cancellationToken);
        await SendQuietlyAsync(
            AccountEmails.CustomerPasswordReset(customer.Email, store.Name, links.CustomerPasswordReset(store.Slug, token)),
            store.Id, cancellationToken);
    }

    /// <summary>False when the link is invalid, expired, used, or for another store.</summary>
    public async Task<bool> ResetPasswordAsync(string token, string newPassword, CancellationToken cancellationToken = default)
    {
        PasswordRules.Validate(newPassword);
        var customer = await RedeemForCustomerAsync(OneTimeTokenPurpose.CustomerPasswordReset, token, cancellationToken);
        if (customer is null)
        {
            return false;
        }
        customer.PasswordHash = passwordHasher.Hash(newPassword);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<CustomerProfileDto?> GetProfileAsync(Guid customerId, CancellationToken cancellationToken = default) =>
        await db.Customers
            .Where(c => c.Id == customerId && c.PasswordHash != null)
            .Select(c => new CustomerProfileDto(c.Name, c.Email, c.MarketingConsentAt != null, c.Phone))
            .SingleOrDefaultAsync(cancellationToken);

    /// <summary>The signed-in customer gives or withdraws marketing consent. Returns false if they have no account.</summary>
    public async Task<bool> SetMarketingConsentAsync(Guid customerId, bool consent, CancellationToken cancellationToken = default)
    {
        var customer = await db.Customers.SingleOrDefaultAsync(c => c.Id == customerId && c.PasswordHash != null, cancellationToken);
        if (customer is null) return false;

        var now = DateTime.UtcNow;
        if (consent) customer.GiveMarketingConsent(now);
        else customer.WithdrawMarketingConsent(now);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private LoginResponse SignIn(Customer customer)
    {
        var token = tokenGenerator.Generate(TokenSubject.For(customer));
        return new LoginResponse(token.Token, token.ExpiresAt, customer.Email, Roles.Customer);
    }

    // Same case-insensitive match checkout uses, so an account and past guest orders share one row.
    private Task<Customer?> FindByEmailAsync(string normalisedEmail, CancellationToken cancellationToken) =>
        db.Customers.SingleOrDefaultAsync(c => c.Email.ToLower() == normalisedEmail, cancellationToken);

    private async Task<Customer?> RedeemForCustomerAsync(OneTimeTokenPurpose purpose, string token, CancellationToken cancellationToken)
    {
        var storeId = tenant.StoreId ?? throw new InvalidOperationException("No store is set for this request.");
        var redeemed = await tokens.RedeemAsync(purpose, token, storeId, cancellationToken);
        return redeemed is null
            ? null
            : await db.Customers.SingleOrDefaultAsync(c => c.Id == redeemed.SubjectId, cancellationToken);
    }

    private async Task<Store> CurrentStoreAsync(CancellationToken cancellationToken)
    {
        var storeId = tenant.StoreId ?? throw new InvalidOperationException("No store is set for this request.");
        return await db.Stores.SingleAsync(s => s.Id == storeId, cancellationToken);
    }

    // Reporting a failure would make "has an account" responses differ from "doesn't".
    private async Task SendQuietlyAsync(EmailMessage message, Guid storeId, CancellationToken cancellationToken)
    {
        try
        {
            await email.SendAsync(message, cancellationToken);
        }
        catch (EmailUnavailableException ex)
        {
            logger.LogWarning(ex, "Customer account email for store {StoreId} could not be sent", storeId);
        }
    }
}
