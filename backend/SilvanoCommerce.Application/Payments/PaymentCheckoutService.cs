using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Payments;

/// <summary>
/// Starts payment for a newly placed order when its store has a gateway connected. Used by OrderService, so it
/// deliberately doesn't depend on OrderService (PaymentService, which does, handles everything after checkout).
/// </summary>
public class PaymentCheckoutService(
    IAppDbContext db,
    ITenantContext tenant,
    PaymentSettingsService settings,
    IPaymentGateway gateway,
    IPaymentLinks links)
{
    /// <summary>The gateway the current store takes payment through, or null (test orders, nothing to pay).</summary>
    public Task<string?> GetProviderAsync(CancellationToken cancellationToken = default) =>
        settings.GetProviderAsync(cancellationToken);

    /// <summary>The signed form that sends the shopper to pay for an order saved as awaiting payment.</summary>
    public async Task<PaymentCheckout> CreateCheckoutAsync(Order order, Customer customer, CancellationToken cancellationToken = default)
    {
        var credentials = await settings.GetCredentialsAsync(cancellationToken)
            ?? throw new InvalidOperationException("This store has no payment gateway connected.");
        var storeId = tenant.StoreId ?? throw new InvalidOperationException("No store is set for this request.");
        var store = await db.Stores.AsNoTracking().SingleAsync(s => s.Id == storeId, cancellationToken);
        var storeName = await db.StoreSettings.AsNoTracking().Select(s => s.StoreName).FirstOrDefaultAsync(cancellationToken)
            ?? store.Name;

        return gateway.CreateCheckout(new PaymentRequest(
            order.Id,
            order.TotalAmount,
            $"Order {order.Id.ToString()[..8]} from {storeName}",
            customer.Name,
            customer.Email,
            new PaymentUrls(
                links.CheckoutComplete(store.Slug, order.Id),
                links.CheckoutCancelled(store.Slug, order.Id),
                links.Notify(gateway.Provider)),
            credentials));
    }
}
