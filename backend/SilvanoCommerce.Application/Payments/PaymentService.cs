using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Payments;

public enum NotificationOutcome
{
    /// <summary>Verified and recorded: the order is now paid.</summary>
    Paid,
    /// <summary>Verified, but the order was already paid (gateways resend notifications). Nothing changed.</summary>
    AlreadyPaid,
    /// <summary>Verified payment for an order already cancelled (e.g. expired). Recorded and flagged for a refund.</summary>
    PaidAfterCancellation,
    /// <summary>Verified, but the payment didn't complete (e.g. failed). Nothing changed.</summary>
    NotCompleted,
    /// <summary>Not verifiable: unknown order, store without a gateway, bad signature, or wrong amount. Nothing changed.</summary>
    Rejected,
}

public record OrderPaymentDto(Guid OrderId, string PaymentStatus, string Status);

/// <summary>
/// Everything after the shopper is sent to pay: the gateway's confirmation, the shopper cancelling, and orders that
/// were never paid. An order only ever becomes paid from a verified gateway notification whose amount matches the
/// order's own total, never from the browser coming back from the gateway.
/// </summary>
public class PaymentService(
    IAppDbContext db,
    ITenantContext tenant,
    PaymentConnectionService connections,
    PaymentGatewayRegistry gateways,
    OrderService orders,
    TimeProvider clock,
    ILogger<PaymentService> logger,
    OrderNotificationService? notifications = null)
{
    /// <summary>
    /// Handles a gateway notification. Runs outside any store (the gateway knows nothing of X-Store): the store is
    /// found from the order the notification names, then set as current, and the notification is verified with that
    /// store's own credentials for that gateway. A notification from one gateway can never pay an order placed
    /// through another.
    /// </summary>
    public async Task<NotificationOutcome> HandleNotificationAsync(
        string provider,
        GatewayNotification notification,
        CancellationToken cancellationToken = default)
    {
        if (gateways.Find(provider) is not { } gateway)
        {
            return Reject(null, $"unsupported provider '{provider}'");
        }

        var subject = gateway.Identify(notification);
        if (subject is null || (subject.OrderId is null && string.IsNullOrEmpty(subject.CheckoutId)))
        {
            return Reject(null, "no order or checkout id");
        }

        // The only cross-store read: just the order's id and store, to know whose credentials to verify with.
        var match = await db.Orders.IgnoreQueryFilters()
            .Where(o => subject.OrderId != null ? o.Id == subject.OrderId : o.PaymentCheckoutId == subject.CheckoutId)
            .Where(o => o.PaymentProvider == gateway.Provider)
            .Select(o => new { o.Id, o.StoreId })
            .FirstOrDefaultAsync(cancellationToken);
        if (match is null)
        {
            // Includes the gateway's events for payments that aren't ours (a Yoco webhook gets the whole account's).
            return Reject(subject.OrderId, $"no {gateway.Provider} order for {subject.CheckoutId ?? subject.OrderId?.ToString()}");
        }
        var orderId = match.Id;
        tenant.SetStore(match.StoreId);

        var credentials = await connections.GetCredentialsAsync(gateway.Provider, cancellationToken);
        if (credentials is null)
        {
            return Reject(orderId, $"the store has no {gateway.Provider} account connected");
        }

        var verified = await gateway.VerifyAsync(notification, credentials, cancellationToken);
        if (!verified.Verified || (verified.OrderId is not null && verified.OrderId != orderId))
        {
            return Reject(orderId, verified.RejectionReason ?? "not verified");
        }

        if (!verified.Completed)
        {
            logger.LogInformation("Payment for order {OrderId} did not complete", orderId);
            return NotificationOutcome.NotCompleted;
        }

        var order = await db.Orders.SingleAsync(o => o.Id == orderId, cancellationToken);
        if (verified.Amount is null || Math.Abs(verified.Amount.Value - order.TotalAmount) > 0.01m)
        {
            return Reject(orderId, $"amount {verified.Amount} doesn't match the order total {order.TotalAmount}");
        }

        if (order.PaymentStatus == PaymentStatus.Paid)
        {
            return NotificationOutcome.AlreadyPaid;
        }

        var now = clock.GetUtcNow().UtcDateTime;
        order.PaymentStatus = PaymentStatus.Paid;
        order.PaymentProvider ??= gateway.Provider;
        order.PaymentReference = verified.Reference;
        order.PaidAt = now;
        order.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);

        if (order.Status == OrderStatus.Cancelled)
        {
            // The shopper paid after the order was released (cancelled, or expired unpaid). The stock may have
            // been sold since, so it isn't re-reserved; the store sees the order flagged for a refund.
            logger.LogWarning("Order {OrderId} was paid after it was cancelled; it needs a refund", orderId);
            return NotificationOutcome.PaidAfterCancellation;
        }

        logger.LogInformation("Order {OrderId} paid via {Provider}", orderId, gateway.Provider);
        if (notifications is not null)
        {
            var paid = await orders.GetOrderByIdAsync(order.Id, cancellationToken);
            await notifications.QueueOrderPlacedAsync(paid!, CancellationToken.None);
        }
        return NotificationOutcome.Paid;
    }

    /// <summary>The order's payment state, for the page the shopper returns to. Null when it's not this store's order.</summary>
    public async Task<OrderPaymentDto?> GetOrderPaymentAsync(Guid orderId, CancellationToken cancellationToken = default) =>
        await db.Orders.AsNoTracking()
            .Where(o => o.Id == orderId)
            .Select(o => new OrderPaymentDto(o.Id, o.PaymentStatus.ToString(), o.Status.ToString()))
            .SingleOrDefaultAsync(cancellationToken);

    /// <summary>
    /// Cancels an order that is still waiting for payment, giving its stock back (the shopper cancelled on the gateway,
    /// or never paid). Does nothing to a paid, cancelled or no-payment order. Returns whether it cancelled.
    /// </summary>
    public async Task<bool> ReleaseUnpaidAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        var order = await db.Orders.AsNoTracking().SingleOrDefaultAsync(o => o.Id == orderId, cancellationToken);
        if (order is null || order.PaymentStatus != PaymentStatus.AwaitingPayment || order.Status == OrderStatus.Cancelled)
        {
            return false;
        }

        // The admin's cancel path, so stock goes back exactly as it does there.
        await orders.UpdateOrderStatusAsync(orderId, nameof(OrderStatus.Cancelled), cancellationToken);
        return true;
    }

    /// <summary>Orders, across all stores, still waiting for payment after <paramref name="unpaidFor"/>.</summary>
    public async Task<List<(Guid OrderId, Guid StoreId)>> FindExpiredUnpaidAsync(TimeSpan unpaidFor, CancellationToken cancellationToken = default)
    {
        var cutoff = clock.GetUtcNow().UtcDateTime - unpaidFor;
        var expired = await db.Orders.IgnoreQueryFilters()
            .Where(o => o.PaymentStatus == PaymentStatus.AwaitingPayment && o.Status != OrderStatus.Cancelled && o.CreatedAt <= cutoff)
            .Select(o => new { o.Id, o.StoreId })
            .ToListAsync(cancellationToken);
        return expired.Select(o => (o.Id, o.StoreId)).ToList();
    }

    private NotificationOutcome Reject(Guid? orderId, string reason)
    {
        logger.LogWarning("Rejected a payment notification for order {OrderId}: {Reason}", orderId, reason);
        return NotificationOutcome.Rejected;
    }
}
