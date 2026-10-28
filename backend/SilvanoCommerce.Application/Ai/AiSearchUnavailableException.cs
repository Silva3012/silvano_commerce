namespace SilvanoCommerce.Application.Ai;

/// <summary>
/// Thrown for any failure in the AI search pipeline (provider error, malformed output,
/// failed validation). Mapped to a 503 by the controller - the storefront's normal
/// product search/filtering is a completely separate path and stays unaffected.
/// </summary>
public class AiSearchUnavailableException(string message) : Exception(message);
