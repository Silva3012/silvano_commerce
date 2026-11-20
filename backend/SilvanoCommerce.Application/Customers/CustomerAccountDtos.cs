using System.ComponentModel.DataAnnotations;

namespace SilvanoCommerce.Application.Customers;

public record CustomerRegistrationRequest(
    [Required, MaxLength(200)] string Name,
    [Required, EmailAddress, MaxLength(320)] string Email
);

// Phone: their latest number, so checkout can fill it in.
public record CustomerProfileDto(string Name, string Email, bool MarketingConsent = false, string? Phone = null);

public record MarketingConsentRequest(bool Consent);
