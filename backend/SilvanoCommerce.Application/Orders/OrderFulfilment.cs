using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Orders;

/// <summary>How the shopper wants their order: "Collection" or "Delivery", an address for delivery, and an optional note.</summary>
public record FulfilmentRequest(string? Method, DeliveryAddressDto? Address = null, string? Note = null);

public record DeliveryAddressDto(string? Line1, string? Line2, string? Suburb, string? City, string? Province, string? PostalCode);

/// <summary>How an order reaches the shopper, as shown to them, the owner and in emails.</summary>
public record OrderFulfilmentDto(string Method, DeliveryAddressDto? Address, string? Note);

/// <summary>The checks on what a shopper enters for collection or delivery. The store arranges both itself (no fees).</summary>
public static partial class FulfilmentRules
{
    public const int MaxNoteLength = 500;
    public const int MaxLineLength = 200;
    public const int MaxPlaceLength = 100;

    /// <summary>South Africa's nine provinces, as shown in the checkout list.</summary>
    public static readonly IReadOnlyList<string> Provinces =
    [
        "Eastern Cape", "Free State", "Gauteng", "KwaZulu-Natal", "Limpopo",
        "Mpumalanga", "North West", "Northern Cape", "Western Cape",
    ];

    /// <summary>
    /// Works out how the order is fulfilled. No method at all (older API callers; the storefront always sends one) means
    /// collection when the store offers it. A delivery needs a full address; a collection ignores any address sent.
    /// </summary>
    public static (FulfilmentMethod Method, DeliveryAddress? Address, string? Note) Resolve(
        FulfilmentRequest? request, bool offersCollection, bool offersDelivery)
    {
        var methodText = request?.Method?.Trim();
        FulfilmentMethod method;
        if (string.IsNullOrEmpty(methodText))
        {
            method = offersCollection
                ? FulfilmentMethod.Collection
                : throw new ValidationException("Choose how to get your order.");
        }
        else if (!Enum.TryParse(methodText, ignoreCase: true, out method) || !Enum.IsDefined(method))
        {
            throw new ValidationException($"'{methodText}' is not a way to get an order. Choose collection or delivery.");
        }

        if (method == FulfilmentMethod.Collection && !offersCollection)
            throw new ValidationException("This store doesn't offer collection. Choose delivery.");
        if (method == FulfilmentMethod.Delivery && !offersDelivery)
            throw new ValidationException("This store doesn't deliver. Choose collection.");

        var note = Tidy(request?.Note);
        if (note is { Length: > MaxNoteLength })
            throw new ValidationException($"The note can be at most {MaxNoteLength} characters.");

        var address = method == FulfilmentMethod.Delivery ? NormaliseAddress(request?.Address) : null;
        return (method, address, note);
    }

    private static DeliveryAddress NormaliseAddress(DeliveryAddressDto? address)
    {
        if (address is null)
            throw new ValidationException("Enter the delivery address.");

        var province = Provinces.FirstOrDefault(p => string.Equals(p, Tidy(address.Province), StringComparison.OrdinalIgnoreCase))
            ?? throw new ValidationException("Choose the province.");
        var postalCode = Tidy(address.PostalCode) ?? string.Empty;
        if (!PostalCode().IsMatch(postalCode))
            throw new ValidationException("The postal code must be 4 digits.");

        return new DeliveryAddress
        {
            Line1 = Required(address.Line1, "street address", MaxLineLength),
            Line2 = Optional(address.Line2, "second address line", MaxLineLength),
            Suburb = Required(address.Suburb, "suburb", MaxPlaceLength),
            City = Required(address.City, "city or town", MaxPlaceLength),
            Province = province,
            PostalCode = postalCode,
        };
    }

    public static DeliveryAddressDto ToDto(DeliveryAddress a) => new(a.Line1, a.Line2, a.Suburb, a.City, a.Province, a.PostalCode);

    /// <summary>One line per part, skipping the empty ones: how an address reads in emails and admin.</summary>
    public static IEnumerable<string> Lines(DeliveryAddressDto a) =>
        new[] { a.Line1, a.Line2, a.Suburb, a.City, $"{a.Province} {a.PostalCode}".Trim() }
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Select(l => l!);

    private static string Required(string? value, string name, int max) =>
        Optional(value, name, max) ?? throw new ValidationException($"Enter the {name}.");

    private static string? Optional(string? value, string name, int max)
    {
        var tidy = Tidy(value);
        if (tidy is { Length: > 0 } && tidy.Length > max)
            throw new ValidationException($"The {name} can be at most {max} characters.");
        return tidy;
    }

    /// <summary>Trimmed, with runs of spaces collapsed on each line; blank becomes null.</summary>
    private static string? Tidy(string? value)
    {
        if (value is null) return null;
        var lines = value.Replace("\r\n", "\n").Split('\n')
            .Select(l => string.Join(' ', l.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));
        var tidy = string.Join('\n', lines).Trim();
        return tidy.Length == 0 ? null : tidy;
    }

    [GeneratedRegex(@"^\d{4}$")]
    private static partial Regex PostalCode();
}
