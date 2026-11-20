namespace SilvanoCommerce.Application.Accounts;

/// <summary>
/// Builds the absolute frontend URLs that emails link to (account and order emails). The frontend's routes are an API
/// concern (implemented in Api from configuration), so Application only asks for "the link".
/// </summary>
public interface IAccountLinks
{
    string StoreVerification(string token);
    string StaffInvite(string storeSlug, string token);
    string PasswordReset(string storeSlug, string token);
    string CustomerSetPassword(string storeSlug, string token);
    string CustomerPasswordReset(string storeSlug, string token);
    string CustomerOrders(string storeSlug);
    string AdminOrder(string storeSlug, Guid orderId);
    /// <summary>The shopper's order status page; the key lets anyone with the email open it, no sign-in.</summary>
    string OrderStatus(string storeSlug, Guid orderId, string key);
}
