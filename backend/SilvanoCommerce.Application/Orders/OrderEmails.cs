using System.Globalization;
using SilvanoCommerce.Application.Email;

namespace SilvanoCommerce.Application.Orders;

/// <summary>The emails sent when an order is placed, built on the shared <see cref="EmailLayout"/>.</summary>
public static class OrderEmails
{
    /// <param name="collectionInfo">Where and when to collect (the store's collection details or address), for collection orders.</param>
    public static EmailMessage Confirmation(OrderDto order, string storeName, string accountLink, string? collectionInfo = null) => EmailLayout.Build(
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
        new EmailAction("View your orders", accountLink),
        "Order history needs an account with this email. You can create one from that page.");

    public static EmailMessage NewOrderAlert(OrderDto order, string ownerEmail, string storeName, string adminOrderLink) => EmailLayout.Build(
        ownerEmail,
        $"New order {ShortId(order)} for {Money(order.TotalAmount)}",
        $"New order on {storeName}",
        [
            $"{order.CustomerName} ({order.CustomerEmail}) placed order {ShortId(order)}.",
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
            ? "Paid with PayFast. This was a sandbox test payment: no real money moved."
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
