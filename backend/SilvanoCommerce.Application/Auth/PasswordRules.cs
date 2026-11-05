using System.ComponentModel.DataAnnotations;

namespace SilvanoCommerce.Application.Auth;

public static class PasswordRules
{
    public const int MinLength = 8;
    public const int MaxLength = 128;

    /// <summary>Length only, per current NIST guidance: long passwords beat composition rules.</summary>
    public static void Validate(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < MinLength)
        {
            throw new ValidationException($"Password must be at least {MinLength} characters.");
        }
        if (password.Length > MaxLength)
        {
            throw new ValidationException($"Password must be at most {MaxLength} characters.");
        }
    }
}
