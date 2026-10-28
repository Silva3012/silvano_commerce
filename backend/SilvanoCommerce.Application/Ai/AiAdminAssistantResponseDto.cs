namespace SilvanoCommerce.Application.Ai;

public record AiAdminAssistantResponseDto(string Answer, List<string> ToolCalls);
