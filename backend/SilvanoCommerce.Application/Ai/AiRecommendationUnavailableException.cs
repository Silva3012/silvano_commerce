namespace SilvanoCommerce.Application.Ai;

/// <summary>
/// Thrown for any failure in the AI recommendation pipeline (provider error, malformed
/// output). Mapped to a 503 by the controller - the rest of the product detail page
/// stays unaffected since recommendations are a separate, non-essential path.
/// </summary>
public class AiRecommendationUnavailableException(string message) : Exception(message);
