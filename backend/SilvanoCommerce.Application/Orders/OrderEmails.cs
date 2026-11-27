using System.Globalization;
using SilvanoCommerce.Application.Email;

namespace SilvanoCommerce.Application.Orders;

/// <summary>The emails sent when an order is placed, built on the shared <see cref="EmailLayout"/>.</summary>
public static class OrderEmails
{
    /// <param name="collectionInfo">Where and when to collect (the store's collection details or address), for collection orders.</param>
    /// <param name="statusLink">The shopper's order status page (opens without signing in).</param>
    public static EmailMessage Confirmation(OrderDto order, string storeName, string statusLink, string? collectionInfo = null) => EmailLayout.Build(
        order.CustomerEmail,
        $"Your {storeName} order {ShortId(order)}",
        $"Thanks for your order, {order.CustomerName}",
        [
            $"We've received your order {ShortId(order)} from {storeName}.",
            .. ItemLines(order),
            $"Total: {Money(order.TotalAmount)}",
            PaymentLine(order),
            .. FulfilmentLines(order, storeName, collectionInfo, forOwner: false),
        ],
        new EmailAction("Track your order", statusLink),
        "We'll email you again when your order is ready to collect or on its way.");

    /// <summary>The store has the order ready: where and when to collect, and the shopper's own note.</summary>
    public static EmailMessage ReadyForCollection(OrderDto order, string storeName, string statusLink, string? collectionInfo) => EmailLayout.Build(
        order.CustomerEmail,
        $"Your {storeName} order {ShortId(order)} is ready to collect",
        "Your order is ready to collect",
        [
            $"Your order {ShortId(order)} from {storeName} is ready.",
            string.IsNullOrWhiteSpace(collectionInfo)
                ? $"{storeName} will let you know where and when to collect."
                : $"Collect from: {OneLine(collectionInfo)}",
            .. NoteLine(order),
            .. ItemLines(order),
        ],
        new EmailAction("Track your order", statusLink),
        $"You're getting this because you ordered from {storeName}.");

    /// <summary>The store has sent the order: the tracking number and link when it gave them.</summary>
    public static EmailMessage Shipped(OrderDto order, string storeName, string statusLink) => EmailLayout.Build(
        order.CustomerEmail,
        $"Your {storeName} order {ShortId(order)} is on its way",
        "Your order is on its way",
        [
            $"{storeName} has sent your order {ShortId(order)}.",
            .. TrackingLines(order),
            .. order.Fulfilment?.Address is { } address
                ? new[] { $"Delivering to: {string.Join(", ", FulfilmentRules.Lines(address))}" }
                : [],
            .. ItemLines(order),
        ],
        new EmailAction("Track your order", statusLink),
        $"You're getting this because you ordered from {storeName}.",
        // The courier's tracking page becomes a link; everything is encoded first, so nothing typed becomes markup.
        linkify: true);

    private static IEnumerable<string> TrackingLines(OrderDto order)
    {
        if (!string.IsNullOrWhiteSpace(order.TrackingNumber)) yield return $"Tracking number: {order.TrackingNumber}";
        if (!string.IsNullOrWhiteSpace(order.TrackingUrl)) yield return $"Track it with the courier: {order.TrackingUrl}";
    }

    private static IEnumerable<string> NoteLine(OrderDto order)
    {
        if (!string.IsNullOrWhiteSpace(order.Fulfilment?.Note)) yield return $"Your note: {OneLine(order.Fulfilment.Note)}";
    }

    public static EmailMessage NewOrderAlert(OrderDto order, string ownerEmail, string storeName, string adminOrderLink) => EmailLayout.Build(
        ownerEmail,
        $"New order {ShortId(order)} for {Money(order.TotalAmount)}",
        $"New order on {storeName}",
        [
            $"{order.CustomerName} ({order.CustomerEmail}) placed order {ShortId(order)}.",
            .. order.CustomerPhone is { } phone ? new[] { $"Phone: {PhoneNumbers.Display(phone)}" } : [],
            .. ItemLines(order),
            $"Total: {Money(order.TotalAmount)}",
            PaymentLine(order),
            .. FulfilmentLines(order, storeName, null, forOwner: true),
        ],
        new EmailAction("Open the order", adminOrderLink),
        "You're getting this because you own this store.");

    // Beta: payments only ever run in the gateway's sandbox (ADR-016), so a paid order still moved no real money.
    private static string PaymentLine(OrderDto order) =>
        order.PaymentStatus == nameof(Domain.Entities.PaymentStatus.Paid)
            ? $"Paid with {order.PaymentProvider ?? "the store's payment gateway"}. This was a sandbox test payment: no real money moved."
            : "No payment has been taken for this order.";

    /// <summary>How the order arrives: collect (with where, for the shopper) or the delivery address, then the shopper's note.</summary>
    private static IEnumerable<string> FulfilmentLines(OrderDto order, string storeName, string? collectionInfo, bool forOwner)
    {
        if (order.Fulfilment is not { } fulfilment) yield break;

        if (fulfilment.Address is { } address)
        {
            yield return $"Delivery to: {string.Join(", ", FulfilmentRules.Lines(address))}";
            yield return forOwner
                ? "You arrange this delivery: no delivery fee was added to the order."
                : $"{storeName} will arrange delivery and be in touch about when it arrives.";
        }
        else
        {
            yield return forOwner
                ? "Collection: the shopper will collect this order."
                : string.IsNullOrWhiteSpace(collectionInfo)
                    ? $"Collection: {storeName} will let you know where and when to collect."
                    : $"Collection: {OneLine(collectionInfo)}";
        }

        if (!string.IsNullOrWhiteSpace(fulfilment.Note))
        {
            yield return $"{(forOwner ? "Note from the shopper" : "Your note")}: {OneLine(fulfilment.Note)}";
        }
    }

    // Email paragraphs don't keep line breaks, so a multi-line text reads as one line.
    private static string OneLine(string text)
    {
        return string.Join(" ", text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()));
    }

    /// <summary>The first block of the order id: enough to tell orders apart in an inbox.</summary>
    public static string ShortId(OrderDto order) => order.Id.ToString()[..8];

    private static IEnumerable<string> ItemLines(OrderDto order) =>
        order.Items.Select(i =>
            $"{i.Quantity} × {i.ProductName}{(string.IsNullOrWhiteSpace(i.SelectedVariation) ? "" : $" ({i.SelectedVariation})")}: {Money(i.Subtotal)}");

    // Same format as the storefront: R1499.00.
    private static string Money(decimal amount) => "R" + amount.ToString("F2", CultureInfo.InvariantCulture);
}
