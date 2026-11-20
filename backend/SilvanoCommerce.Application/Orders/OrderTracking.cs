using System.ComponentModel.DataAnnotations;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Orders;

/// <summary>
/// The key in an order status page link: names one order of one store, can't be read or edited, and doesn't expire,
/// so the link in any order email keeps working. Lets guests (no account) follow their order.
/// </summary>
public interface IOrderStatusKeys
{
    string Create(Guid storeId, Guid orderId);
    bool TryRead(string key, out Guid storeId, out Guid orderId);
}

/// <summary>The owner or staff moving an order on: a fulfilment status, and tracking details for a shipped order.</summary>
public record UpdateFulfilmentRequest(string? Status, string? TrackingNumber = null, string? TrackingUrl = null);

/// <summary>What the shopper's order status page shows: no email, and the delivery address without its street line.</summary>
public record ShopperOrderDto(
    Guid Id,
    string CustomerFirstName,
    DateTime CreatedAt,
    string Status,
    string PaymentStatus,
    string? FulfilmentMethod,
    string FulfilmentStatus,
    string FulfilmentLabel,
    DateTime? FulfilmentUpdatedAt,
    string? TrackingNumber,
    string? TrackingUrl,
    /// <summary>Suburb, city, province and postal code; never the street, since the link can be forwarded.</summary>
    string? DeliveryArea,
    string? Note,
    decimal TotalAmount,
    List<OrderItemDto> Items);

/// <summary>The rules for moving an order through fulfilment.</summary>
public static class FulfilmentStatusRules
{
    public const int MaxTrackingNumberLength = 100;
    public const int MaxTrackingUrlLength = 500;

    /// <summary>The steps an order can be at: collection and delivery each have their own middle step.</summary>
    public static IReadOnlyList<FulfilmentStatus> AllowedFor(FulfilmentMethod? method) => method switch
    {
        FulfilmentMethod.Collection => [FulfilmentStatus.Unfulfilled, FulfilmentStatus.ReadyForCollection, FulfilmentStatus.Delivered],
        FulfilmentMethod.Delivery => [FulfilmentStatus.Unfulfilled, FulfilmentStatus.Shipped, FulfilmentStatus.Delivered],
        // Orders from before shoppers chose a method: any step.
        _ => Enum.GetValues<FulfilmentStatus>(),
    };

    /// <summary>
    /// Checks a requested change and returns the new status with tidy tracking details. Tracking belongs to shipped
    /// orders only; any other status clears it.
    /// </summary>
    public static (FulfilmentStatus Status, string? TrackingNumber, string? TrackingUrl) Check(Order order, UpdateFulfilmentRequest request)
    {
        var text = request.Status?.Trim();
        if (string.IsNullOrEmpty(text) || !Enum.TryParse<FulfilmentStatus>(text, ignoreCase: true, out var status) || !Enum.IsDefined(status))
            throw new ValidationException($"'{text}' is not a fulfilment status.");
        if (order.Status == OrderStatus.Cancelled)
            throw new ValidationException("This order is cancelled, so it can't be fulfilled.");
        if (order.PaymentStatus == PaymentStatus.AwaitingPayment)
            throw new ValidationException("This order is waiting for payment, so it can't be fulfilled yet.");
        if (!AllowedFor(order.FulfilmentMethod).Contains(status))
        {
            throw new ValidationException(status switch
            {
                FulfilmentStatus.Shipped => "This order is for collection, so it isn't shipped. Mark it ready for collection.",
                FulfilmentStatus.ReadyForCollection => "This order is for delivery, so it isn't collected. Mark it shipped.",
                _ => $"'{status}' doesn't apply to this order.",
            });
        }

        var number = Tidy(request.TrackingNumber);
        var url = Tidy(request.TrackingUrl);
        if (status != FulfilmentStatus.Shipped)
        {
            if (number is not null || url is not null)
                throw new ValidationException("Tracking details are only for shipped orders.");
            return (status, null, null);
        }

        if (number is { Length: > MaxTrackingNumberLength })
            throw new ValidationException($"The tracking number can be at most {MaxTrackingNumberLength} characters.");
        if (url is not null
            && (url.Length > MaxTrackingUrlLength
                || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
                || uri.Scheme != Uri.UriSchemeHttps
                || string.IsNullOrEmpty(uri.Host)
                || !string.IsNullOrEmpty(uri.UserInfo)))
            throw new ValidationException("The tracking link must be a web address starting with https://.");
        return (status, number, url);
    }

    /// <summary>The words shoppers and owners see for a step, which depend on how the order arrives.</summary>
    public static string Label(FulfilmentStatus status, FulfilmentMethod? method) => status switch
    {
        FulfilmentStatus.Unfulfilled => "Being prepared",
        FulfilmentStatus.ReadyForCollection => "Ready for collection",
        FulfilmentStatus.Shipped => "On its way",
        FulfilmentStatus.Delivered => method == FulfilmentMethod.Collection ? "Collected" : "Delivered",
        _ => status.ToString(),
    };

    private static string? Tidy(string? value)
    {
        var tidy = value?.Trim();
        return string.IsNullOrEmpty(tidy) ? null : tidy;
    }
}
