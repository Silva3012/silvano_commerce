using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using SilvanoCommerce.Application.Orders;

namespace SilvanoCommerce.Infrastructure.Orders;

/// <summary>
/// Order status page keys sealed with ASP.NET Core Data Protection, like unsubscribe tokens: the store and order ids
/// inside can't be read or changed, so a key can't be edited to open someone else's order. No expiry, so an old email's
/// link still works; the keys live in the database, so every replica can read them.
/// </summary>
public class DataProtectionOrderStatusKeys(IDataProtectionProvider provider) : IOrderStatusKeys
{
    private readonly IDataProtector _protector = provider.CreateProtector("SilvanoCommerce.OrderStatus.v1");

    public string Create(Guid storeId, Guid orderId) => _protector.Protect($"{storeId:N}.{orderId:N}");

    public bool TryRead(string key, out Guid storeId, out Guid orderId)
    {
        storeId = orderId = Guid.Empty;
        string plain;
        try
        {
            plain = _protector.Unprotect(key);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return false;
        }

        var parts = plain.Split('.');
        return parts.Length == 2
            && Guid.TryParseExact(parts[0], "N", out storeId)
            && Guid.TryParseExact(parts[1], "N", out orderId);
    }
}
