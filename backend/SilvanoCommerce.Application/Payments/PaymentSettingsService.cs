using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Payments;

/// <summary>What the store admin sees about its connected gateway. Secrets are never sent back, only whether they're set.</summary>
public record PaymentSettingsDto(bool Connected, string? Provider, string? MerchantId, bool HasPassphrase, bool UsesTestMerchant, DateTime? UpdatedAt);

public record SavePayFastSettingsRequest(string MerchantId, string MerchantKey, string? Passphrase);

/// <summary>
/// A store's connected payment gateway (PayFast during the beta; sandbox only). Credentials are encrypted before they're
/// stored and only ever decrypted to sign a checkout or verify a notification.
/// </summary>
public partial class PaymentSettingsService(IAppDbContext db, ISecretProtector protector)
{
    public const string PayFast = "PayFast";

    /// <summary>
    /// PayFast's public sandbox merchant, published in PayFast's own SDK examples. Lets a tester try paying without
    /// opening a PayFast account: payments land in PayFast's shared sandbox account, and no real money moves.
    /// </summary>
    public static readonly GatewayCredentials PayFastTestMerchant = new("10000100", "46f0cd694581a", "jt7NOE43FZPn");

    public async Task<PaymentSettingsDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var settings = await db.StorePaymentSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        return settings is null
            ? new PaymentSettingsDto(false, null, null, false, false, null)
            : new PaymentSettingsDto(
                true,
                settings.Provider,
                settings.MerchantId,
                settings.ProtectedPassphrase is not null,
                settings.MerchantId == PayFastTestMerchant.MerchantId,
                settings.UpdatedAt);
    }

    /// <summary>The gateway shoppers pay through, or null when the store takes test orders without payment.</summary>
    public async Task<string?> GetProviderAsync(CancellationToken cancellationToken = default) =>
        await db.StorePaymentSettings.AsNoTracking().Select(s => s.Provider).FirstOrDefaultAsync(cancellationToken);

    public async Task<PaymentSettingsDto> SavePayFastAsync(SavePayFastSettingsRequest request, CancellationToken cancellationToken = default)
    {
        var merchantId = request.MerchantId?.Trim() ?? "";
        var merchantKey = request.MerchantKey?.Trim() ?? "";
        var passphrase = string.IsNullOrWhiteSpace(request.Passphrase) ? null : request.Passphrase.Trim();

        if (!MerchantIdPattern().IsMatch(merchantId))
            throw new ValidationException("Merchant ID must be the number shown in your PayFast account (digits only).");
        if (!MerchantKeyPattern().IsMatch(merchantKey))
            throw new ValidationException("Merchant key must be the letters and digits shown in your PayFast account.");
        if (passphrase is not null && passphrase.Length > 100)
            throw new ValidationException("Passphrase must be 100 characters or fewer.");

        return await SaveAsync(new GatewayCredentials(merchantId, merchantKey, passphrase), cancellationToken);
    }

    public Task<PaymentSettingsDto> UsePayFastTestMerchantAsync(CancellationToken cancellationToken = default) =>
        SaveAsync(PayFastTestMerchant, cancellationToken);

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        var settings = await db.StorePaymentSettings.FirstOrDefaultAsync(cancellationToken);
        if (settings is not null)
        {
            db.StorePaymentSettings.Remove(settings);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>The current store's decrypted credentials, for signing and verifying only. Null when none are connected.</summary>
    public async Task<GatewayCredentials?> GetCredentialsAsync(CancellationToken cancellationToken = default)
    {
        var settings = await db.StorePaymentSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        return settings is null
            ? null
            : new GatewayCredentials(
                settings.MerchantId,
                protector.Unprotect(settings.ProtectedMerchantKey),
                settings.ProtectedPassphrase is null ? null : protector.Unprotect(settings.ProtectedPassphrase));
    }

    private async Task<PaymentSettingsDto> SaveAsync(GatewayCredentials credentials, CancellationToken cancellationToken)
    {
        var settings = await db.StorePaymentSettings.FirstOrDefaultAsync(cancellationToken);
        if (settings is null)
        {
            settings = new StorePaymentSettings { Id = Guid.NewGuid() };
            db.StorePaymentSettings.Add(settings);
        }

        settings.Provider = PayFast;
        settings.MerchantId = credentials.MerchantId;
        settings.ProtectedMerchantKey = protector.Protect(credentials.MerchantKey);
        settings.ProtectedPassphrase = credentials.Passphrase is null ? null : protector.Protect(credentials.Passphrase);
        settings.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(cancellationToken);
    }

    [GeneratedRegex("^[0-9]{1,20}$")]
    private static partial Regex MerchantIdPattern();

    [GeneratedRegex("^[A-Za-z0-9]{1,50}$")]
    private static partial Regex MerchantKeyPattern();
}
