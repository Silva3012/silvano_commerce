using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Payments;

/// <summary>
/// A connected gateway as the owner sees it. Only the non-secret settings come back (e.g. the merchant id); secrets
/// are never returned, only which ones are set. <see cref="UsesTestMerchant"/> flags a store still on PayFast's shared
/// test merchant, which no longer works.
/// </summary>
public record PaymentConnectionDto(
    string Provider,
    string DisplayName,
    Dictionary<string, string> Settings,
    List<string> SecretsSet,
    bool UsesTestMerchant,
    DateTime UpdatedAt);

/// <summary>A gateway the store can connect, with the form fields to show.</summary>
public record AvailableGatewayDto(string Provider, string DisplayName, List<CredentialField> Fields);

public record PaymentSettingsDto(List<PaymentConnectionDto> Connections, List<AvailableGatewayDto> Gateways)
{
    public bool Connected => Connections.Count > 0;
}

/// <summary>A way shoppers can pay at this store's checkout.</summary>
public record PaymentMethodOptionDto(string Provider, string DisplayName);

/// <summary>
/// The gateways a store has connected (sandbox only in the beta). Each adapter checks and tests the owner's values;
/// this service stores them, secrets encrypted one by one, and only decrypts them to create a checkout or verify a
/// notification.
/// </summary>
public class PaymentConnectionService(
    IAppDbContext db,
    ISecretProtector protector,
    PaymentGatewayRegistry gateways,
    IPaymentLinks links,
    ILogger<PaymentConnectionService> logger)
{
    public async Task<PaymentSettingsDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var connections = new List<PaymentConnectionDto>();
        foreach (var row in await Rows(cancellationToken))
        {
            if (gateways.Find(row.Provider) is not { } gateway)
            {
                continue;
            }
            var settings = Read(row.Settings);
            var secretsSet = Read(row.Secrets).Keys.Where(k => gateway.CredentialFields.Any(f => f.Name == k)).ToList();
            var usesTestMerchant = gateway.Provider == PaymentProviders.PayFast
                && settings.GetValueOrDefault("merchantId") == PaymentProviders.PayFastSharedTestMerchantId;
            connections.Add(new PaymentConnectionDto(gateway.Provider, gateway.DisplayName, settings, secretsSet, usesTestMerchant, row.UpdatedAt));
        }
        var available = gateways.All
            .Select(g => new AvailableGatewayDto(g.Provider, g.DisplayName, g.CredentialFields.ToList()))
            .ToList();
        return new PaymentSettingsDto(connections, available);
    }

    /// <summary>The ways shoppers can pay, in the order they were connected. Empty: the store takes test orders.</summary>
    public async Task<List<PaymentMethodOptionDto>> GetMethodsAsync(CancellationToken cancellationToken = default) =>
        (await Rows(cancellationToken))
            .Select(r => gateways.Find(r.Provider))
            .OfType<IPaymentGateway>()
            .Select(g => new PaymentMethodOptionDto(g.Provider, g.DisplayName))
            .ToList();

    /// <summary>
    /// The gateway an order is paid through: the one the shopper chose, or the store's first when they didn't choose
    /// (older callers). Null when the store has none (a test order). A choice the store doesn't offer is refused.
    /// </summary>
    public async Task<string?> ResolveProviderAsync(string? requested, CancellationToken cancellationToken = default)
    {
        var methods = await GetMethodsAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(requested))
        {
            return methods.FirstOrDefault()?.Provider;
        }
        return methods.FirstOrDefault(m => string.Equals(m.Provider, requested.Trim(), StringComparison.OrdinalIgnoreCase))?.Provider
            ?? throw new ValidationException("This store doesn't take that payment method. Choose another way to pay.");
    }

    /// <summary>Connects (or reconnects) a gateway with the owner's values. Unknown gateway: <see cref="KeyNotFoundException"/>.</summary>
    public async Task<PaymentSettingsDto> ConnectAsync(
        string provider,
        IReadOnlyDictionary<string, string?> values,
        CancellationToken cancellationToken = default)
    {
        var gateway = gateways.Find(provider) ?? throw new KeyNotFoundException($"Unknown payment gateway '{provider}'.");
        var existing = await db.StorePaymentConnections.FirstOrDefaultAsync(c => c.Provider == gateway.Provider, cancellationToken);

        // Tested against the gateway first: a wrong key never replaces a working connection.
        var connection = await gateway.ConnectAsync(values, links.Notify(gateway.Provider), cancellationToken);

        if (existing is null)
        {
            existing = new StorePaymentConnection { Id = Guid.NewGuid(), Provider = gateway.Provider, CreatedAt = DateTime.UtcNow };
            db.StorePaymentConnections.Add(existing);
        }
        else
        {
            await DisconnectAtGatewayAsync(gateway, existing, cancellationToken);
        }

        existing.Settings = Write(connection.Settings);
        existing.Secrets = Write(connection.Secrets.ToDictionary(s => s.Key, s => protector.Protect(s.Value)));
        existing.WebhookId = connection.WebhookId;
        existing.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(cancellationToken);
    }

    /// <summary>Disconnects one gateway (no-op when it isn't connected). Shoppers can no longer choose it.</summary>
    public async Task DisconnectAsync(string provider, CancellationToken cancellationToken = default)
    {
        var gateway = gateways.Find(provider);
        var name = gateway?.Provider ?? provider;
        var row = await db.StorePaymentConnections.FirstOrDefaultAsync(c => c.Provider == name, cancellationToken);
        if (row is null)
        {
            return;
        }
        if (gateway is not null)
        {
            await DisconnectAtGatewayAsync(gateway, row, cancellationToken);
        }
        db.StorePaymentConnections.Remove(row);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The current store's decrypted values for one gateway, for its adapter only. Null when not connected.</summary>
    public async Task<GatewayCredentials?> GetCredentialsAsync(string provider, CancellationToken cancellationToken = default)
    {
        var row = await db.StorePaymentConnections.AsNoTracking().FirstOrDefaultAsync(c => c.Provider == provider, cancellationToken);
        return row is null ? null : Decrypt(row);
    }

    private GatewayCredentials Decrypt(StorePaymentConnection row)
    {
        var values = Read(row.Settings);
        foreach (var (name, value) in Read(row.Secrets))
        {
            values[name] = protector.Unprotect(value);
        }
        return new GatewayCredentials(values);
    }

    private async Task DisconnectAtGatewayAsync(IPaymentGateway gateway, StorePaymentConnection row, CancellationToken cancellationToken)
    {
        try
        {
            await gateway.DisconnectAsync(Decrypt(row), row.WebhookId, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The store can always disconnect; a webhook left behind only sends notifications we reject.
            logger.LogWarning(ex, "Couldn't undo the {Provider} connection at the gateway", gateway.Provider);
        }
    }

    // Ordered by when each was connected: the first is the default for callers that don't choose.
    private async Task<List<StorePaymentConnection>> Rows(CancellationToken cancellationToken) =>
        await db.StorePaymentConnections.AsNoTracking().OrderBy(c => c.CreatedAt).ToListAsync(cancellationToken);

    private static Dictionary<string, string> Read(string json) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(string.IsNullOrWhiteSpace(json) ? "{}" : json) ?? [];

    private static string Write(Dictionary<string, string> values) => JsonSerializer.Serialize(values);
}
