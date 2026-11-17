using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SilvanoCommerce.Api.Auth;
using SilvanoCommerce.Application.Customers;

namespace SilvanoCommerce.Api.Controllers
{
    /// <summary>
    /// The store's customers, for its owner and staff (who already see shoppers' names and emails on orders). The
    /// marketing list download is for the owner only.
    /// </summary>
    [ApiController]
    [Route("api/customers")]
    [Authorize(Policy = Policies.StoreAdmin)]
    public class CustomersController(CustomerService customerService) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<List<CustomerSummaryDto>>> ListCustomers(
            [FromQuery] string? search, [FromQuery] bool marketingConsentOnly, CancellationToken cancellationToken) =>
            Ok(await customerService.ListAsync(new CustomerFilter(search, marketingConsentOnly), cancellationToken));

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<CustomerDetailDto>> GetCustomer(Guid id, CancellationToken cancellationToken)
        {
            var customer = await customerService.GetAsync(id, cancellationToken);
            return customer is null ? NotFound() : Ok(customer);
        }

        /// <summary>The customers who agreed to marketing, as a CSV file.</summary>
        [HttpGet("marketing-list")]
        [Authorize(Policy = Policies.StoreOwner)]
        public async Task<IActionResult> MarketingList(CancellationToken cancellationToken)
        {
            var csv = await customerService.ExportMarketingListAsync(cancellationToken);
            // With a byte order mark so Excel reads names with accents correctly.
            var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray();
            return File(bytes, "text/csv; charset=utf-8", "marketing-list.csv");
        }
    }
}
