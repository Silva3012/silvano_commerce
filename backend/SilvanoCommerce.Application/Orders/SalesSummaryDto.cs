namespace SilvanoCommerce.Application.Orders;

/// <summary>
/// The store's sales at a glance. Revenue (in total and per channel) and the per-channel order counts leave out
/// cancelled orders and those still waiting for payment; <see cref="TotalOrders"/> and the status counts include all.
/// </summary>
public record SalesSummaryDto(
    int TotalOrders,
    decimal TotalRevenue,
    Dictionary<string, int> OrdersByStatus,
    Dictionary<string, int> OrdersByChannel,
    Dictionary<string, decimal> RevenueByChannel
);
