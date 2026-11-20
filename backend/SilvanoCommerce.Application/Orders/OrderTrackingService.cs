using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Orders;

/// <summary>
/// Getting the order to the shopper: the owner or staff move it on (ready to collect, shipped with tracking,
/// delivered), the shopper hears about the two steps that need them to act, and anyone holding the order's status key
/// (from an order email, or their account) can follow it without signing in.
/// </summary>
public class OrderTrackingService(
    IAppDbContext db,
    ITenantContext tenant,
    OrderService orders,
    IOrderStatusKeys keys,
    OrderNotificationService? notifications = null,
    TimeProvider? clock = null)
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    /// <summary>
    /// Moves an order to a fulfilment status (see <see cref="FulfilmentStatusRules"/>). The shopper is emailed only when
    /// it actually changes to ready for collection or shipped; going back a step, or saving the same step, sends nothing.
    /// </summary>
    public async Task<OrderDto> UpdateFulfilmentAsync(Guid orderId, UpdateFulfilmentRequest request, CancellationToken cancellationToken = default)
    {
        var order = await db.Orders.SingleOrDefaultAsync(o => o.Id == orderId, cancellationToken)
            ?? throw new KeyNotFoundException($"Order '{orderId}' was not found.");

        var (status, trackingNumber, trackingUrl) = FulfilmentStatusRules.Check(order, request);
        var changed = status != order.FulfilmentStatus;
        var now = _clock.GetUtcNow().UtcDateTime;

        order.FulfilmentStatus = status;
        order.TrackingNumber = trackingNumber;
        order.TrackingUrl = trackingUrl;
        if (changed)
        {
            order.FulfilmentUpdatedAt = now;
        }
        order.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);

        var dto = (await orders.GetOrderByIdAsync(orderId, cancellationToken))!;
        if (changed && status is FulfilmentStatus.ReadyForCollection or FulfilmentStatus.Shipped && notifications is not null)
        {
            // Queued, never sent here: the status is saved whatever happens to the email.
            await notifications.QueueFulfilmentUpdateAsync(dto, CancellationToken.None);
        }
        return dto;
    }

    /// <summary>
    /// The order a status page key names, as the shopper sees it. Null for a key that's broken, edited, or for another
    /// store (the request's store must be the key's), so a link can't be replayed against a different store.
    /// </summary>
    public async Task<ShopperOrderDto?> GetForShopperAsync(string? key, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(key)
            || !keys.TryRead(key, out var storeId, out var orderId)
            || tenant.StoreId != storeId)
        {
            return null;
        }

        var order = await orders.GetOrderByIdAsync(orderId, cancellationToken);
        if (order is null) return null;

        var method = Enum.TryParse<FulfilmentMethod>(order.Fulfilment?.Method, out var m) ? m : (FulfilmentMethod?)null;
        var status = Enum.Parse<FulfilmentStatus>(order.FulfilmentStatus);
        var address = order.Fulfilment?.Address;
        return new ShopperOrderDto(
            order.Id,
            order.CustomerName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? order.CustomerName,
            order.CreatedAt,
            order.Status,
            order.PaymentStatus,
            order.Fulfilment?.Method,
            order.FulfilmentStatus,
            FulfilmentStatusRules.Label(status, method),
            order.FulfilmentUpdatedAt,
            order.TrackingNumber,
            order.TrackingUrl,
            address is null ? null : string.Join(", ", new[] { address.Suburb, address.City, $"{address.Province} {address.PostalCode}" }
                .Where(p => !string.IsNullOrWhiteSpace(p))),
            order.Fulfilment?.Note,
            order.TotalAmount,
            order.Items);
    }

    /// <summary>The shopper's own orders, each with the key to its status page (for the account page's links).</summary>
    public List<OrderDto> WithStatusKeys(IEnumerable<OrderDto> customerOrders)
    {
        var storeId = tenant.StoreId ?? throw new InvalidOperationException("No store is set for this request.");
        return customerOrders.Select(o => o with { StatusKey = keys.Create(storeId, o.Id) }).ToList();
    }
}
