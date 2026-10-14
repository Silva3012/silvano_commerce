using System.ComponentModel.DataAnnotations;

namespace SilvanoCommerce.Application.Auth;

public record LoginRequest(
    [Required, EmailAddress, MaxLength(320)] string Email,
    [Required, MaxLength(200)] string Password
);
