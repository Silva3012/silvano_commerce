namespace SilvanoCommerce.Application.Auth;

public record LoginResponse(string AccessToken, DateTime ExpiresAt, string Email, string Role);
