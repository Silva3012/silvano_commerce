using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Accounts;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Orders;

/// <summary>
/// Queues the emails for a newly placed order: a confirmation to the shopper and an alert to each of the
/// store's owners. Never throws and never waits on sending - an order must succeed whatever happens to
/// its emails, so every failure here is logged and swallowed.
/// </summary>
public class OrderNotificationService(
    IAppDbContext db,
    ITenantContext tenant,
    IEmailOutbox outbox,
    IAccountLinks links,
    ILogger<OrderNotificationService> logger)
{
    public async Task QueueOrderPlacedAsync(OrderDto order, CancellationToken cancellationToken = default)
    {
        try
        {
            var storeId = tenant.StoreId ?? throw new InvalidOperationException("No store is set for this request.");
            var store = await db.Stores.SingleAsync(s => s.Id == storeId, cancellationToken);
            var settings = await db.StoreSettings.SingleOrDefaultAsync(cancellationToken);
            // The name shoppers see on the storefront, which owners can change in store settings.
            var storeName = settings?.StoreName ?? store.Name;

            // Where to collect: the owner's own words, else the address shown in the storefront footer.
            var collectionInfo = settings?.CollectionDetails ?? settings?.Address;
            Queue(OrderEmails.Confirmation(order, storeName, links.CustomerOrders(store.Slug), collectionInfo), order);

            // Owners who have set a password; staff and pending invites don't get order alerts.
            var owners = await db.Users
                .Where(u => u.Role == UserRole.Owner && u.PasswordHash != null)
                .Select(u => u.Email)
                .ToListAsync(cancellationToken);
            foreach (var owner in owners)
            {
                Queue(OrderEmails.NewOrderAlert(order, owner, storeName, links.AdminOrder(store.Slug, order.Id)), order);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not queue the emails for order {OrderId}", order.Id);
        }
    }

    private void Queue(EmailMessage message, OrderDto order)
    {
        if (!outbox.TryEnqueue(message))
        {
            logger.LogWarning("Email queue full; dropped '{Subject}' for order {OrderId}", message.Subject, order.Id);
        }
    }
}
