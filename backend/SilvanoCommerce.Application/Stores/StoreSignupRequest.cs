using System.ComponentModel.DataAnnotations;

namespace SilvanoCommerce.Application.Stores;

public record StoreSignupRequest(
    [Required, MaxLength(100)] string StoreName,
    [Required, MaxLength(63)] string Slug,
    [Required, EmailAddress, MaxLength(320)] string Email,
    [Required] string Password
);

/// <summary>Asks for a new confirmation email for a store that hasn't been confirmed yet.</summary>
public record ResendStoreVerificationRequest(
    [Required, MaxLength(63)] string Slug,
    [Required, EmailAddress, MaxLength(320)] string Email
);

public record SlugAvailability(bool Available, string? Reason);

public record StoreSignupResult(string Slug);

/// <summary>A verified signup: the store is now open and its owner is signed in.</summary>
public record StoreVerified(string Slug, Auth.LoginResponse Login);
