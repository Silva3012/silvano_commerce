using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Payments;

/// <summary>
/// Starts payment for a newly placed order through the gateway the shopper chose. Used by OrderService, so it
/// deliberately doesn't depend on OrderService (PaymentService, which does, handles everything after checkout).
/// </summary>
public class PaymentCheckoutService(
    IAppDbContext db,
    ITenantContext tenant,
    PaymentConnectionService connections,
    PaymentGatewayRegistry gateways,
    IPaymentLinks links)
{
    /// <summary>The gateway the order will be paid through, or null (test orders, nothing to pay).</summary>
    public Task<string?> ResolveProviderAsync(string? requested, CancellationToken cancellationToken = default) =>
        connections.ResolveProviderAsync(requested, cancellationToken);

    /// <summary>
    /// Where to send the shopper to pay for an order saved as awaiting payment. The gateway's checkout id, when it
    /// has one, is saved on the order: that's how its confirmation is matched back.
    /// </summary>
    public async Task<PaymentCheckout> CreateCheckoutAsync(Order order, Customer customer, CancellationToken cancellationToken = default)
    {
        var gateway = gateways.Find(order.PaymentProvider)
            ?? throw new InvalidOperationException($"No payment gateway '{order.PaymentProvider}'.");
        var credentials = await connections.GetCredentialsAsync(gateway.Provider, cancellationToken)
            ?? throw new PaymentUnavailableException("This store's payment method was just disconnected. Choose another way to pay.");
        var storeId = tenant.StoreId ?? throw new InvalidOperationException("No store is set for this request.");
        var store = await db.Stores.AsNoTracking().SingleAsync(s => s.Id == storeId, cancellationToken);
        var storeName = await db.StoreSettings.AsNoTracking().Select(s => s.StoreName).FirstOrDefaultAsync(cancellationToken)
            ?? store.Name;

        var checkout = await gateway.CreateCheckoutAsync(new PaymentRequest(
            order.Id,
            order.TotalAmount,
            $"Order {order.Id.ToString()[..8]} from {storeName}",
            customer.Name,
            customer.Email,
            new PaymentUrls(
                links.CheckoutComplete(store.Slug, order.Id),
                links.CheckoutCancelled(store.Slug, order.Id),
                links.Notify(gateway.Provider)),
            credentials), cancellationToken);

        if (checkout.CheckoutId is not null)
        {
            var saved = await db.Orders.SingleAsync(o => o.Id == order.Id, cancellationToken);
            saved.PaymentCheckoutId = checkout.CheckoutId;
            await db.SaveChangesAsync(cancellationToken);
        }
        return checkout;
    }
}
