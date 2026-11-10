using System.Text.Json;
using Microsoft.Extensions.Logging;
using SilvanoCommerce.Application.Ai.Prompts;
using SilvanoCommerce.Application.Inventories;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Application.Products;
using SilvanoCommerce.Application.Settings;

namespace SilvanoCommerce.Application.Ai
{
    public class AiAdminAssistantService(
        IAiProvider aiProvider,
        ProductService productService,
        InventoryService inventoryService,
        OrderService orderService,
        StoreSettingsService storeSettingsService,
        ILogger<AiAdminAssistantService> logger)
    {
        private static readonly List<AiToolDefinition> Tools =
        [
            new("get_products",
                "List products, optionally filtered by category, colour, texture, size, length range, or max price.",
                """{"type":"object","properties":{"category":{"type":"string"},"colour":{"type":"string"},"texture":{"type":"string"},"size":{"type":"string"},"minLength":{"type":"number"},"maxLength":{"type":"number"},"maxPrice":{"type":"number"}}}"""),
            new("get_product",
                "Get full details (including variants and stock) for one product by its ID.",
                """{"type":"object","properties":{"productId":{"type":"string","description":"The product's GUID id"}},"required":["productId"]}"""),
            new("get_low_stock_products",
                "List product variants that are low in stock (quantity at or below the low-stock threshold).",
                """{"type":"object","properties":{}}"""),
            new("get_inventory",
                "List stock quantities for every active product variant.",
                """{"type":"object","properties":{}}"""),
            new("get_orders",
                "List all orders, newest first.",
                """{"type":"object","properties":{}}"""),
            new("get_order",
                "Get full details for one order by its ID.",
                """{"type":"object","properties":{"orderId":{"type":"string","description":"The order's GUID id"}},"required":["orderId"]}"""),
            new("get_sales_summary",
                "Get aggregate sales figures: total order count, total revenue, and order counts by status.",
                """{"type":"object","properties":{}}"""),
        ];

        public async Task<AiAdminAssistantResponseDto> AskAsync(string question, CancellationToken cancellationToken = default)
        {
            var calledTools = new List<string>();

            async Task<string> ExecuteToolAsync(string name, string inputJson, CancellationToken ct)
            {
                if (!Tools.Any(t => t.Name == name))
                {
                    logger.LogInformation("Admin assistant requested unavailable tool '{ToolName}'", name);
                    return JsonSerializer.Serialize(new { error = $"Tool '{name}' is not available." });
                }

                string result;
                try
                {
                    result = await DispatchAsync(name, inputJson, ct);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Admin assistant tool '{ToolName}' failed", name);
                    return JsonSerializer.Serialize(new { error = $"Tool '{name}' failed to execute." });
                }

                calledTools.Add(name);
                logger.LogInformation("Admin assistant called tool '{ToolName}'", name);
                return result;
            }

            var settings = await storeSettingsService.GetAsync(cancellationToken);

            string answer;
            try
            {
                answer = await aiProvider.RunToolConversationAsync(
                    AdminAssistantPrompt.Build(settings.BusinessDescription), question, Tools, ExecuteToolAsync, cancellationToken);
            }
            catch (Exception ex) when (ex is not AiAdminAssistantUnavailableException)
            {
                throw new AiAdminAssistantUnavailableException("AI admin assistant is temporarily unavailable.");
            }

            return new AiAdminAssistantResponseDto(answer, calledTools.Distinct().ToList());
        }

        private async Task<string> DispatchAsync(string name, string inputJson, CancellationToken ct)
        {
            switch (name)
            {
                case "get_products":
                {
                    var filter = ParseProductFilter(inputJson);
                    var products = await productService.GetAllProductsAsync(filter, ct);
                    return JsonSerializer.Serialize(products);
                }
                case "get_product":
                {
                    if (!TryGetGuid(inputJson, "productId", out var productId))
                        return JsonSerializer.Serialize(new { error = "A valid productId is required." });

                    var product = await productService.GetProductByIdAsync(productId, includeInactive: true, ct);
                    return product is null
                        ? JsonSerializer.Serialize(new { error = $"No product found with id '{productId}'." })
                        : JsonSerializer.Serialize(product);
                }
                case "get_low_stock_products":
                    return JsonSerializer.Serialize(await inventoryService.GetAllInventoryAsync(lowStockOnly: true, cancellationToken: ct));
                case "get_inventory":
                    return JsonSerializer.Serialize(await inventoryService.GetAllInventoryAsync(lowStockOnly: false, cancellationToken: ct));
                case "get_orders":
                    return JsonSerializer.Serialize(await orderService.GetAllOrdersAsync(ct));
                case "get_order":
                {
                    if (!TryGetGuid(inputJson, "orderId", out var orderId))
                        return JsonSerializer.Serialize(new { error = "A valid orderId is required." });

                    var order = await orderService.GetOrderByIdAsync(orderId, ct);
                    return order is null
                        ? JsonSerializer.Serialize(new { error = $"No order found with id '{orderId}'." })
                        : JsonSerializer.Serialize(order);
                }
                case "get_sales_summary":
                    return JsonSerializer.Serialize(await orderService.GetSalesSummaryAsync(ct));
                default:
                    return JsonSerializer.Serialize(new { error = $"Tool '{name}' is not available." });
            }
        }

        private static ProductFilter ParseProductFilter(string inputJson)
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(inputJson) ? "{}" : inputJson);
            var root = doc.RootElement;

            string? GetString(string property) =>
                root.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
                    ? value.GetString()
                    : null;

            decimal? GetDecimal(string property) =>
                root.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Number
                    ? value.GetDecimal()
                    : null;

            return new ProductFilter(
                Category: GetString("category"),
                Colour: GetString("colour"),
                Texture: GetString("texture"),
                MinLength: GetDecimal("minLength"),
                MaxLength: GetDecimal("maxLength"),
                MaxPrice: GetDecimal("maxPrice"),
                IncludeInactive: true,
                Size: GetString("size"));
        }

        private static bool TryGetGuid(string inputJson, string property, out Guid value)
        {
            value = Guid.Empty;
            try
            {
                using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(inputJson) ? "{}" : inputJson);
                return doc.RootElement.TryGetProperty(property, out var element)
                    && element.ValueKind == JsonValueKind.String
                    && Guid.TryParse(element.GetString(), out value);
            }
            catch (JsonException)
            {
                return false;
            }
        }
    }
}
