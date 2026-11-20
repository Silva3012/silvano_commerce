using System.ComponentModel.DataAnnotations;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Orders;

/// <summary>
/// Phone numbers as stores need them: one international form (E.164, +27821234567) whatever the shopper typed, so the
/// owner can call or WhatsApp them. South African numbers are the default.
/// </summary>
public static class PhoneNumbers
{
    public const int MaxLength = 16; // "+" and up to 15 digits

    public const string Invalid = "Enter a phone number like 082 123 4567.";

    /// <summary>
    /// "082 123 4567", "0821234567", "27821234567" and "+27 82 123 4567" all become +27821234567; another country's
    /// number is kept when it starts with + (8 to 15 digits). Spaces, dashes, dots and brackets are ignored.
    /// </summary>
    public static string Normalise(string? input)
    {
        var text = input?.Trim() ?? string.Empty;
        if (text.Length == 0)
            throw new ValidationException("Enter your phone number, so the store can contact you about this order.");
        if (text.Any(c => !(char.IsAsciiDigit(c) || c is ' ' or '-' or '.' or '(' or ')' or '+')) || text.LastIndexOf('+') > 0)
            throw new ValidationException(Invalid);

        var digits = new string(text.Where(char.IsAsciiDigit).ToArray());
        if (text.StartsWith('+'))
        {
            // +27 with the local 0 left in (+27 082 …) is a common slip; drop it.
            if (digits.StartsWith("270") && digits.Length == 12) digits = "27" + digits[3..];
            return digits.Length is >= 8 and <= 15 ? "+" + digits : throw new ValidationException(Invalid);
        }
        if (digits.Length == 10 && digits[0] == '0' && digits[1] != '0') return "+27" + digits[1..];
        if (digits.Length == 11 && digits.StartsWith("27")) return "+" + digits;
        throw new ValidationException(Invalid);
    }

    /// <summary>A South African number written the local way (+27 82 123 4567) for people to read; others as stored.</summary>
    public static string Display(string phone) =>
        phone.StartsWith("+27") && phone.Length == 12
            ? $"+27 {phone[3..5]} {phone[5..8]} {phone[8..]}"
            : phone;
}

/// <summary>The ?ch= tag on shared links, turned into a <see cref="SalesChannel"/>.</summary>
public static class SalesChannels
{
    /// <summary>No tag is Web; a tag we know (any case) is that channel; anything else is Other.</summary>
    public static SalesChannel FromTag(string? tag)
    {
        var text = tag?.Trim();
        if (string.IsNullOrEmpty(text)) return SalesChannel.Web;
        return Enum.TryParse<SalesChannel>(text, ignoreCase: true, out var channel) && Enum.IsDefined(channel) && !int.TryParse(text, out _)
            ? channel
            : SalesChannel.Other;
    }
}
