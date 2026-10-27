using System.ComponentModel.DataAnnotations;

namespace SilvanoCommerce.Application.Inventories;

public record UpdateStockRequest(
    [Range(0, int.MaxValue)] int Quantity
);
