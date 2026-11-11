namespace SilvanoCommerce.Application.Payments;

/// <summary>
/// The absolute URLs a gateway is given: where the shopper lands after paying or cancelling (frontend pages) and where
/// the gateway posts its confirmation (this API). Implemented in Api from configuration, like IAccountLinks.
/// </summary>
public interface IPaymentLinks
{
    string CheckoutComplete(string storeSlug, Guid orderId);
    string CheckoutCancelled(string storeSlug, Guid orderId);
    string Notify(string provider);
}
