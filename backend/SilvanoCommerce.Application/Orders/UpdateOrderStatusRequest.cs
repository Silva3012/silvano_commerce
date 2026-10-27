using System.ComponentModel.DataAnnotations;

namespace SilvanoCommerce.Application.Orders;

public record UpdateOrderStatusRequest(
    [Required] string Status
);
