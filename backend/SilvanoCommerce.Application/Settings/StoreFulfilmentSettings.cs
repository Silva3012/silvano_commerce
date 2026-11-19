using System.ComponentModel.DataAnnotations;

namespace SilvanoCommerce.Application.Settings;

/// <summary>
/// How shoppers can get their orders from this store, and what checkout tells them about each way. Both the settings
/// DTO's part and the request for <c>PUT /api/store-settings/fulfilment</c> (replaced as a whole).
/// </summary>
public record StoreFulfilmentSettings(bool OffersCollection, bool OffersDelivery, string? CollectionDetails, string? DeliveryDetails)
{
    public const int MaxDetailsLength = 300;

    public static readonly StoreFulfilmentSettings Default = new(true, true, null, null);

    /// <summary>Checks the settings and tidies the texts (trimmed; blank becomes null).</summary>
    public StoreFulfilmentSettings Normalised()
    {
        if (!OffersCollection && !OffersDelivery)
            throw new ValidationException("Offer at least one way to get orders: collection or delivery.");
        return this with { CollectionDetails = Details(CollectionDetails, "collection"), DeliveryDetails = Details(DeliveryDetails, "delivery") };
    }

    private static string? Details(string? value, string kind)
    {
        var tidy = value?.Replace("\r\n", "\n").Trim();
        if (string.IsNullOrEmpty(tidy)) return null;
        if (tidy.Length > MaxDetailsLength)
            throw new ValidationException($"The {kind} details can be at most {MaxDetailsLength} characters.");
        return tidy;
    }
}
