using System.ComponentModel.DataAnnotations;

namespace SilvanoCommerce.Application.Customers;

public record CustomerRegistrationRequest(
    [Required, MaxLength(200)] string Name,
    [Required, EmailAddress, MaxLength(320)] string Email
);

public record CustomerProfileDto(string Name, string Email, bool MarketingConsent = false);

public record MarketingConsentRequest(bool Consent);
