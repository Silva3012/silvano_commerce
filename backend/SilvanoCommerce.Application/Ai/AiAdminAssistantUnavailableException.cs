namespace SilvanoCommerce.Application.Ai;

/// <summary>
/// Thrown for any failure in the AI admin assistant's tool-calling conversation (provider
/// error, malformed output, exceeding the tool-call iteration bound). Mapped to a 503 by
/// the controller.
/// </summary>
public class AiAdminAssistantUnavailableException(string message) : Exception(message);
