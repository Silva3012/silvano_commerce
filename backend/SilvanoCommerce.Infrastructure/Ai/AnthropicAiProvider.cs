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
        public Task<string> GenerateStructuredOutputAsync(
            string systemPrompt,
            string userMessage,
            string jsonSchema,
            CancellationToken cancellationToken = default) =>
            GenerateStructuredOutputAsync(systemPrompt, userMessage, jsonSchema, image: null, cancellationToken);

        /// <summary>
        /// The same structured output, with an optional image the model looks at (sent base64, ahead of the text, and
        /// not kept). Image drafts need more room for the reply, so they get a larger token budget.
        /// </summary>
        public async Task<string> GenerateStructuredOutputAsync(
            string systemPrompt,
            string userMessage,
            string jsonSchema,
            AiImage? image,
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
                    MaxTokens = image is null ? 1024 : 2048,
                    System = systemPrompt,
                    OutputConfig = new OutputConfig
                    {
                        Effort = Effort.Low,
                        Format = new JsonOutputFormat { Schema = schema },
                    },
                    Messages = [new MessageParam(UserContent(userMessage, image), null)],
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

        private static UserMessageParam UserContent(string text, AiImage? image)
        {
            if (image is null) return new UserMessageParam(text);
            List<ContentBlockParam> content =
            [
                new ImageBlockParam
                {
                    Source = new Base64ImageSource
                    {
                        Data = Convert.ToBase64String(image.Data),
                        MediaType = image.MediaType switch
                        {
                            "image/png" => MediaType.ImagePng,
                            "image/webp" => MediaType.ImageWebP,
                            _ => MediaType.ImageJpeg,
                        },
                    },
                },
                new TextBlockParam { Text = text },
            ];
            return new UserMessageParam(content);
        }

        private const int MaxToolIterations = 5;

        public async Task<string> RunToolConversationAsync(
            string systemPrompt,
            string userMessage,
            List<AiToolDefinition> tools,
            Func<string, string, CancellationToken, Task<string>> executeToolAsync,
            CancellationToken cancellationToken = default)
        {
            var apiKey = options.Value.ApiKey;
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                throw new AiAdminAssistantUnavailableException("AI provider is not configured.");
            }

            AnthropicClient client = new() { ApiKey = apiKey };

            List<ToolUnion> anthropicTools = tools.Select(t =>
            {
                var schema = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(t.InputSchemaJson)
                    ?? throw new InvalidOperationException($"Tool '{t.Name}' schema failed to parse.");

                return (ToolUnion)new Tool
                {
                    Name = t.Name,
                    Description = t.Description,
                    InputSchema = new()
                    {
                        Properties = schema.TryGetValue("properties", out var props)
                            ? JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(props.GetRawText())
                            : null,
                        Required = schema.TryGetValue("required", out var req)
                            ? JsonSerializer.Deserialize<List<string>>(req.GetRawText())
                            : null,
                    },
                };
            }).ToList();

            List<MessageParam> messages = [new(new UserMessageParam(userMessage), null)];

            for (var iteration = 0; iteration < MaxToolIterations; iteration++)
            {
                Message response;
                try
                {
                    response = await client.Messages.Create(new MessageCreateParams
                    {
                        Model = options.Value.Model,
                        MaxTokens = 1024,
                        System = systemPrompt,
                        Tools = anthropicTools,
                        Messages = messages,
                    }, cancellationToken: cancellationToken);
                }
                catch (Exception ex) when (ex is not AiAdminAssistantUnavailableException)
                {
                    logger.LogWarning(ex, "AI provider tool-conversation request failed");
                    throw new AiAdminAssistantUnavailableException("AI provider request failed.");
                }

                var blocks = response.Content.Select(b => b.Value).ToList();
                var toolUseBlocks = blocks.OfType<ToolUseBlock>().ToList();

                if (toolUseBlocks.Count == 0)
                {
                    var text = blocks.OfType<TextBlock>().FirstOrDefault()?.Text;
                    if (string.IsNullOrWhiteSpace(text))
                    {
                        throw new AiAdminAssistantUnavailableException("AI provider returned an empty response.");
                    }
                    return text;
                }

                List<ContentBlockParam> assistantContent = [];
                List<ContentBlockParam> toolResults = [];

                foreach (var block in blocks)
                {
                    if (block is TextBlock text)
                    {
                        assistantContent.Add(new TextBlockParam { Text = text.Text });
                    }
                    else if (block is ToolUseBlock toolUse)
                    {
                        assistantContent.Add(new ToolUseBlockParam
                        {
                            ID = toolUse.ID,
                            Name = toolUse.Name,
                            Input = toolUse.Input,
                        });

                        var inputJson = JsonSerializer.Serialize(toolUse.Input);
                        string result;
                        try
                        {
                            result = await executeToolAsync(toolUse.Name, inputJson, cancellationToken);
                        }
                        catch (Exception ex)
                        {
                            logger.LogWarning(ex, "Tool '{ToolName}' execution callback threw", toolUse.Name);
                            result = JsonSerializer.Serialize(new { error = "Tool execution failed." });
                        }

                        toolResults.Add(new ToolResultBlockParam
                        {
                            ToolUseID = toolUse.ID,
                            Content = result,
                        });
                    }
                }

                messages =
                [
                    .. messages,
                    new MessageParam(new AssistantMessageParam(assistantContent), null),
                    new MessageParam(new UserMessageParam(toolResults), null),
                ];
            }

            throw new AiAdminAssistantUnavailableException("AI admin assistant exceeded the maximum number of tool-call steps.");
        }
    }
}
