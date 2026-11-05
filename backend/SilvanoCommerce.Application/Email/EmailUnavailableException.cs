namespace SilvanoCommerce.Application.Email;

/// <summary>
/// Email couldn't be sent (not configured, or the provider rejected it). The message is safe to show;
/// the underlying cause is logged by the sender, never returned to callers.
/// </summary>
public class EmailUnavailableException(string message, Exception? inner = null) : Exception(message, inner);
