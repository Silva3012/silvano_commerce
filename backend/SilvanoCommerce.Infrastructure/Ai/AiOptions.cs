namespace SilvanoCommerce.Infrastructure.Ai;

public class AiOptions
{
    public const string SectionName = "Ai";

    public string Provider { get; set; } = "Anthropic";
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "claude-opus-5-5";
}
