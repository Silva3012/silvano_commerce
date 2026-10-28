using System.ComponentModel.DataAnnotations;

namespace SilvanoCommerce.Application.Ai;

public record AiProductSearchRequest(
    [Required, MaxLength(500)] string Query
);
