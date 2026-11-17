using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Payments;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Orders
{
    public class OrderService(
        IAppDbContext dbContext,
        OrderNotificationService? notifications = null,
        PaymentCheckoutService? payments = null)
    {
        public async Task<OrderDto> CreateOrderAsync(CreateOrderRequest request, CancellationToken cancellationToken = default)
        {
            var orderItems = new List<OrderItem>();

            foreach (var itemRequest in request.Items)
            {
                var variant = await dbContext.ProductVariants
                    .Include(v => v.Product)
                        .ThenInclude(p => p.Category)
                    .Include(v => v.Inventory)
                    .SingleOrDefaultAsync(v => v.Id == itemRequest.ProductVariantId && v.IsActive, cancellationToken)
                    ?? throw new ValidationException($"Product variant '{itemRequest.ProductVariantId}' does not exist or is not active.");

                // An active variant isn't enough: a cart can still hold an item whose product (or its
                // category) has since been taken off the storefront.
                if (!variant.Product.IsActive || variant.Product.Category.IsActive != true)
                {
                    throw new ValidationException($"'{variant.Product.Name}' is no longer available.");
                }

                var availableQuantity = variant.Inventory?.Quantity ?? 0;
                if (availableQuantity < itemRequest.Quantity)
                {
                    throw new ValidationException(
                        $"Insufficient stock for '{variant.Product.Name}' ({variant.Sku}). Requested {itemRequest.Quantity}, available {availableQuantity}.");
                }

                var unitPrice = variant.Price;
                var subtotal = unitPrice * itemRequest.Quantity;

                orderItems.Add(new OrderItem
                {
                    Id = Guid.NewGuid(),
                    ProductVariant = variant,
                    ProductVariantId = variant.Id,
                    Quantity = itemRequest.Quantity,
                    UnitPrice = unitPrice,
                    Subtotal = subtotal,
                });

                variant.Inventory!.Quantity -= itemRequest.Quantity;
            }

            var customer = await dbContext.Customers
                .SingleOrDefaultAsync(c => c.Email.ToLower() == request.CustomerEmail.ToLower(), cancellationToken);

            if (customer is null)
            {
                customer = new Customer
                {
                    Id = Guid.NewGuid(),
                    Name = request.CustomerName,
                    Email = request.CustomerEmail,
                    CreatedAt = DateTime.UtcNow,
                };
                dbContext.Customers.Add(customer);
            }
            if (request.MarketingConsent)
            {
                customer.GiveMarketingConsent(DateTime.UtcNow);
            }

            // A store with a payment gateway connected takes payment; without one, orders are test orders.
            var paymentProvider = payments is null ? null : await payments.GetProviderAsync(cancellationToken);

            var now = DateTime.UtcNow;
            var order = new Order
            {
                Id = Guid.NewGuid(),
                Customer = customer,
                CustomerId = customer.Id,
                Status = OrderStatus.Pending,
                TotalAmount = orderItems.Sum(i => i.Subtotal),
                PaymentStatus = paymentProvider is null ? PaymentStatus.NotRequired : PaymentStatus.AwaitingPayment,
                PaymentProvider = paymentProvider,
                CreatedAt = now,
                UpdatedAt = now,
                Items = orderItems,
            };

            dbContext.Orders.Add(order);
            await dbContext.SaveChangesAsync(cancellationToken);

            if (paymentProvider is not null)
            {
                // The stock stays reserved while the shopper pays. The order's emails go out once the gateway
                // confirms payment (PaymentService), and an order never paid is released after a while.
                var checkout = await payments!.CreateCheckoutAsync(order, customer, cancellationToken);
                return ToDto(order, customer) with { Payment = checkout };
            }

            var placed = ToDto(order, customer);
            // Only after the order is saved, and never able to fail it: this queues emails, it doesn't send them.
            if (notifications is not null)
            {
                await notifications.QueueOrderPlacedAsync(placed, CancellationToken.None);
            }
            return placed;
        }

        public async Task<List<OrderDto>> GetAllOrdersAsync(CancellationToken cancellationToken = default)
        {
            var orders = await dbContext.Orders
                .Include(o => o.Customer)
                .Include(o => o.Items).ThenInclude(i => i.ProductVariant).ThenInclude(v => v.Product)
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync(cancellationToken);

            return orders.Select(o => ToDto(o, o.Customer)).ToList();
        }

        /// <summary>One customer's orders, newest first (their account's order history).</summary>
        public async Task<List<OrderDto>> GetOrdersForCustomerAsync(Guid customerId, CancellationToken cancellationToken = default)
        {
            var orders = await dbContext.Orders
                .Include(o => o.Customer)
                .Include(o => o.Items).ThenInclude(i => i.ProductVariant).ThenInclude(v => v.Product)
                .Where(o => o.CustomerId == customerId)
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync(cancellationToken);

            return orders.Select(o => ToDto(o, o.Customer)).ToList();
        }

        public async Task<OrderDto?> GetOrderByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var order = await dbContext.Orders
                .Include(o => o.Customer)
                .Include(o => o.Items).ThenInclude(i => i.ProductVariant).ThenInclude(v => v.Product)
                .SingleOrDefaultAsync(o => o.Id == id, cancellationToken);

            return order is null ? null : ToDto(order, order.Customer);
        }

        public async Task<SalesSummaryDto> GetSalesSummaryAsync(CancellationToken cancellationToken = default)
        {
            var orders = await dbContext.Orders.ToListAsync(cancellationToken);

            var totalRevenue = orders
                .Where(o => o.Status != OrderStatus.Cancelled)
                .Sum(o => o.TotalAmount);

            var ordersByStatus = orders
                .GroupBy(o => o.Status.ToString())
                .ToDictionary(g => g.Key, g => g.Count());

            return new SalesSummaryDto(orders.Count, totalRevenue, ordersByStatus);
        }

        public async Task<OrderDto> UpdateOrderStatusAsync(Guid id, string statusValue, CancellationToken cancellationToken = default)
        {
            if (!Enum.TryParse<OrderStatus>(statusValue, ignoreCase: true, out var newStatus))
            {
                throw new ValidationException($"'{statusValue}' is not a valid order status.");
            }

            var order = await dbContext.Orders
                .Include(o => o.Customer)
                .Include(o => o.Items).ThenInclude(i => i.ProductVariant).ThenInclude(v => v.Product)
                .Include(o => o.Items).ThenInclude(i => i.ProductVariant).ThenInclude(v => v.Inventory)
                .SingleOrDefaultAsync(o => o.Id == id, cancellationToken)
                ?? throw new KeyNotFoundException($"Order '{id}' was not found.");

            var wasCancelled = order.Status == OrderStatus.Cancelled;
            var willBeCancelled = newStatus == OrderStatus.Cancelled;

            if (willBeCancelled && !wasCancelled)
            {
                // Cancelling releases the stock the order had reserved.
                foreach (var item in order.Items)
                {
                    item.ProductVariant.Inventory!.Quantity += item.Quantity;
                }
            }
            else if (wasCancelled && !willBeCancelled)
            {
                // Un-cancelling re-reserves stock - validate everything is available before changing anything.
                foreach (var item in order.Items)
                {
                    var available = item.ProductVariant.Inventory?.Quantity ?? 0;
                    if (available < item.Quantity)
                    {
                        throw new ValidationException(
                            $"Cannot change status: insufficient stock for '{item.ProductVariant.Product.Name}' ({item.ProductVariant.Sku}). Available {available}, needed {item.Quantity}.");
                    }
                }

                foreach (var item in order.Items)
                {
                    item.ProductVariant.Inventory!.Quantity -= item.Quantity;
                }
            }

            order.Status = newStatus;
            order.UpdatedAt = DateTime.UtcNow;

            await dbContext.SaveChangesAsync(cancellationToken);

            return ToDto(order, order.Customer);
        }

        private static OrderDto ToDto(Order order, Customer customer)
        {
            return new OrderDto(
                order.Id,
                customer.Id,
                customer.Name,
                customer.Email,
                order.Status.ToString(),
                order.TotalAmount,
                order.CreatedAt,
                order.Items.Select(i => new OrderItemDto(
                    i.Id,
                    i.ProductVariantId,
                    i.ProductVariant.Product.Id,
                    i.ProductVariant.Product.Name,
                    BuildVariationLabel(i.ProductVariant),
                    i.Quantity,
                    i.UnitPrice,
                    i.Subtotal
                )).ToList(),
                order.PaymentStatus.ToString(),
                order.PaidAt
            );
        }

        private static string BuildVariationLabel(ProductVariant variant)
        {
            var parts = new[] { variant.Length, variant.Colour, variant.Texture, variant.Size }
                .Where(p => !string.IsNullOrWhiteSpace(p));
            var label = string.Join(" / ", parts);
            return string.IsNullOrEmpty(label) ? variant.Sku : label;
        }
    }
}
