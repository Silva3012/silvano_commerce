using Microsoft.AspNetCore.DataProtection;
using SilvanoCommerce.Application.Payments;

namespace SilvanoCommerce.Infrastructure.Payments;

/// <summary>
/// ASP.NET Core Data Protection (authenticated encryption, keys rotated automatically). Its keys are kept in the
/// database (Program.cs), so every replica and every restart can decrypt. The keys therefore sit beside the
/// ciphertext: acceptable for sandbox-only beta credentials, and the thing to move to Key Vault before live payments
/// (ADR-016).
/// </summary>
public class DataProtectionSecretProtector(IDataProtectionProvider provider) : ISecretProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector("SilvanoCommerce.PaymentCredentials.v1");

    public string Protect(string plaintext) => _protector.Protect(plaintext);

    public string Unprotect(string protectedValue) => _protector.Unprotect(protectedValue);
}
