using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Customers;

/// <summary>One of the store's customers as the admin list shows them.</summary>
public record CustomerSummaryDto(
    Guid Id,
    string Name,
    string Email,
    /// <summary>Their latest phone number (+27…), for contacting them about orders; null if they never gave one.</summary>
    string? Phone,
    bool HasAccount,
    int OrderCount,
    decimal TotalSpent,
    DateTime? LastOrderAt,
    DateTime CreatedAt,
    DateTime? MarketingConsentAt,
    DateTime? MarketingConsentWithdrawnAt);

public record CustomerDetailDto(CustomerSummaryDto Customer, List<OrderDto> Orders);

public record CustomerFilter(string? Search = null, bool MarketingConsentOnly = false);

/// <summary>
/// The store's customers for its owner and staff: everyone who has ordered or registered, guests included. Every query
/// goes through the store filter, so a store only ever sees its own customers.
/// </summary>
public class CustomerService(IAppDbContext dbContext, OrderService orders)
{
    /// <summary>
    /// The customers, most recent buyers first. "Spent" counts orders that went through: not cancelled and not still
    /// waiting for payment. No paging yet: fine at beta scale.
    /// </summary>
    public async Task<List<CustomerSummaryDto>> ListAsync(CustomerFilter? filter = null, CancellationToken cancellationToken = default)
    {
        filter ??= new CustomerFilter();
        var query = dbContext.Customers.AsNoTracking();

        if (filter.MarketingConsentOnly)
        {
            query = query.Where(c => c.MarketingConsentAt != null);
        }
        var search = filter.Search?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(c => c.Name.ToLower().Contains(search) || c.Email.ToLower().Contains(search));
        }

        var customers = await Summaries(query).ToListAsync(cancellationToken);
        return customers
            .OrderByDescending(c => c.LastOrderAt ?? DateTime.MinValue)
            .ThenByDescending(c => c.CreatedAt)
            .ToList();
    }

    /// <summary>The customer and all their orders, newest first, or null if they aren't this store's.</summary>
    public async Task<CustomerDetailDto?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var customer = await Summaries(dbContext.Customers.AsNoTracking().Where(c => c.Id == id)).SingleOrDefaultAsync(cancellationToken);
        if (customer is null) return null;
        var customerOrders = await orders.GetOrdersForCustomerAsync(id, cancellationToken);
        return new CustomerDetailDto(customer, customerOrders);
    }

    /// <summary>
    /// A CSV of the customers who agreed to marketing (name, email, when they agreed), for the owner to use in a mailing
    /// tool. Only consenting customers are ever included. Cells that a spreadsheet would treat as a formula are
    /// neutralised (<see cref="MarketingListCsv"/>).
    /// </summary>
    public async Task<string> ExportMarketingListAsync(CancellationToken cancellationToken = default)
    {
        var rows = await dbContext.Customers.AsNoTracking()
            .Where(c => c.MarketingConsentAt != null)
            .OrderBy(c => c.Email)
            .Select(c => new { c.Name, c.Email, c.MarketingConsentAt })
            .ToListAsync(cancellationToken);

        return MarketingListCsv.Build(rows.Select(r => new MarketingListRow(r.Name, r.Email, r.MarketingConsentAt!.Value)));
    }

    private static IQueryable<CustomerSummaryDto> Summaries(IQueryable<Customer> customers) =>
        customers.Select(c => new CustomerSummaryDto(
            c.Id,
            c.Name,
            c.Email,
            c.Phone,
            c.PasswordHash != null,
            c.Orders.Count,
            c.Orders
                .Where(o => o.Status != OrderStatus.Cancelled && o.PaymentStatus != PaymentStatus.AwaitingPayment)
                .Sum(o => (decimal?)o.TotalAmount) ?? 0m,
            c.Orders.Max(o => (DateTime?)o.CreatedAt),
            c.CreatedAt,
            c.MarketingConsentAt,
            c.MarketingConsentWithdrawnAt));
}
