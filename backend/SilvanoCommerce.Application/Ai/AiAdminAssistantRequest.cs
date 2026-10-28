using System.ComponentModel.DataAnnotations;

namespace SilvanoCommerce.Application.Ai;

public record AiAdminAssistantRequest(
    [Required, MaxLength(1000)] string Question
);
