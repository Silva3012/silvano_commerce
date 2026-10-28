using System.Text.Json;
using Anthropic;
using Anthropic.Models.Messages;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SilvanoCommerce.Application.Ai;

namespace SilvanoCommerce.Infrastructure.Ai
{
    /// <summary>
    /// Concrete IAiProvider backed by the Anthropic Messages API, using structured
    /// output (OutputConfig.Format) rather than "please output JSON" prompting, so
    /// the response is guaranteed to match the given schema rather than merely
    /// plausible-looking text.
    /// </summary>
    public class AnthropicAiProvider(IOptions<AiOptions> options, ILogger<AnthropicAiProvider> logger) : IAiProvider
    {
        public async Task<string> GenerateStructuredOutputAsync(
            string systemPrompt,
            string userMessage,
            string jsonSchema,
            CancellationToken cancellationToken = default)
        {
            var apiKey = options.Value.ApiKey;
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                throw new AiSearchUnavailableException("AI provider is not configured.");
            }

            var schema = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(jsonSchema)
                ?? throw new InvalidOperationException("AI search JSON schema failed to parse.");

            AnthropicClient client = new() { ApiKey = apiKey };

            Message response;
            try
            {
                response = await client.Messages.Create(new MessageCreateParams
                {
                    Model = options.Value.Model,
                    MaxTokens = 1024,
                    System = systemPrompt,
                    OutputConfig = new OutputConfig
                    {
                        Effort = Effort.Low,
                        Format = new JsonOutputFormat { Schema = schema },
                    },
                    Messages = [new MessageParam(new UserMessageParam(userMessage), null)],
                }, cancellationToken: cancellationToken);
            }
            catch (Exception ex) when (ex is not AiSearchUnavailableException)
            {
                logger.LogWarning(ex, "AI provider request failed");
                throw new AiSearchUnavailableException("AI provider request failed.");
            }

            var text = response.Content
                .Select(block => block.Value)
                .OfType<TextBlock>()
                .FirstOrDefault()?.Text;

            if (string.IsNullOrWhiteSpace(text))
            {
                throw new AiSearchUnavailableException("AI provider returned an empty response.");
            }

            return text;
        }
    }
}
