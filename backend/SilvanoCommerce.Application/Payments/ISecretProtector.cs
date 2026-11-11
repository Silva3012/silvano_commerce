namespace SilvanoCommerce.Application.Payments;

/// <summary>Encrypts secrets stored in the database (a store's gateway credentials).</summary>
public interface ISecretProtector
{
    string Protect(string plaintext);
    string Unprotect(string protectedValue);
}
