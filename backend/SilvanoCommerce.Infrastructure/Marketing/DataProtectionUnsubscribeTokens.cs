using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using SilvanoCommerce.Application.Marketing;

namespace SilvanoCommerce.Infrastructure.Marketing;

/// <summary>
/// Unsubscribe tokens sealed with ASP.NET Core Data Protection (authenticated encryption): the store and customer ids
/// inside can't be read or changed, so a token can't be edited to unsubscribe someone else. They don't expire, since an
/// old email's link should still work. The keys live in the database (Program.cs), so every replica can read them, and
/// retired keys are kept, so tokens survive key rotation.
/// </summary>
public class DataProtectionUnsubscribeTokens(IDataProtectionProvider provider) : IUnsubscribeTokens
{
    private readonly IDataProtector _protector = provider.CreateProtector("SilvanoCommerce.Unsubscribe.v1");

    // Protect(string) returns base64url text, which is safe in a URL as it is.
    public string Create(Guid storeId, Guid customerId) => _protector.Protect($"{storeId:N}.{customerId:N}");

    public bool TryRead(string token, out Guid storeId, out Guid customerId)
    {
        storeId = customerId = Guid.Empty;
        string plain;
        try
        {
            plain = _protector.Unprotect(token);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return false;
        }

        var parts = plain.Split('.');
        return parts.Length == 2
            && Guid.TryParseExact(parts[0], "N", out storeId)
            && Guid.TryParseExact(parts[1], "N", out customerId);
    }
}
