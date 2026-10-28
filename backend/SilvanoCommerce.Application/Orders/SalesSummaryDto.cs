namespace SilvanoCommerce.Application.Orders;

public record SalesSummaryDto(
    int TotalOrders,
    decimal TotalRevenue,
    Dictionary<string, int> OrdersByStatus
);
