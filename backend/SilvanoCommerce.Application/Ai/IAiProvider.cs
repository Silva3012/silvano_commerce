namespace SilvanoCommerce.Application.Ai;

public interface IAiProvider
{
    Task<string> GenerateStructuredOutputAsync(
        string systemPrompt,
        string userMessage,
        string jsonSchema,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Structured output from text and, optionally, one image the model looks at. Providers that can't see images
    /// keep this default, which only accepts text (an image would be silently ignored otherwise).
    /// </summary>
    Task<string> GenerateStructuredOutputAsync(
        string systemPrompt,
        string userMessage,
        string jsonSchema,
        AiImage? image,
        CancellationToken cancellationToken = default) =>
        image is null
            ? GenerateStructuredOutputAsync(systemPrompt, userMessage, jsonSchema, cancellationToken)
            : throw new NotSupportedException("This AI provider can't read images.");

    /// <summary>
    /// Runs a tool-calling conversation: the model may request named tools zero or more
    /// times, each dispatched through <paramref name="executeToolAsync"/>, until it settles
    /// on a final natural-language answer. The callback is the sole authority on what
    /// actually executes - this method never interprets tool names itself.
    /// </summary>
    Task<string> RunToolConversationAsync(
        string systemPrompt,
        string userMessage,
        List<AiToolDefinition> tools,
        Func<string, string, CancellationToken, Task<string>> executeToolAsync,
        CancellationToken cancellationToken = default);
}
