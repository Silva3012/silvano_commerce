namespace SilvanoCommerce.Application.Ai;

public interface IAiProvider
{
    Task<string> GenerateStructuredOutputAsync(
        string systemPrompt,
        string userMessage,
        string jsonSchema,
        CancellationToken cancellationToken = default);
}
