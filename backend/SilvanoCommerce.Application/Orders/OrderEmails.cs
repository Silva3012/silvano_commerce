using System.Globalization;
using SilvanoCommerce.Application.Email;

namespace SilvanoCommerce.Application.Orders;

/// <summary>The emails sent when an order is placed, built on the shared <see cref="EmailLayout"/>.</summary>
public static class OrderEmails
{
    public static EmailMessage Confirmation(OrderDto order, string storeName, string accountLink) => EmailLayout.Build(
        order.CustomerEmail,
        $"Your {storeName} order {ShortId(order)}",
        $"Thanks for your order, {order.CustomerName}",
        [
            $"We've received your order {ShortId(order)} from {storeName}.",
            .. ItemLines(order),
            $"Total: {Money(order.TotalAmount)}",
            "No payment has been taken for this order.",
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
        ],
        new EmailAction("Open the order", adminOrderLink),
        "You're getting this because you own this store.");

    /// <summary>The first block of the order id: enough to tell orders apart in an inbox.</summary>
    public static string ShortId(OrderDto order) => order.Id.ToString()[..8];

    private static IEnumerable<string> ItemLines(OrderDto order) =>
        order.Items.Select(i =>
            $"{i.Quantity} × {i.ProductName}{(string.IsNullOrWhiteSpace(i.SelectedVariation) ? "" : $" ({i.SelectedVariation})")}: {Money(i.Subtotal)}");

    // Same format as the storefront: R1499.00.
    private static string Money(decimal amount) => "R" + amount.ToString("F2", CultureInfo.InvariantCulture);
}
