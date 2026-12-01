using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Inventories;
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
            var (order, customer, paymentProvider) = await WithStockRetryAsync(() => SaveNewOrderAsync(request, cancellationToken), cancellationToken);

            if (paymentProvider is not null)
            {
                // The stock stays reserved while the shopper pays. The order's emails go out once the gateway
                // confirms payment (PaymentService), and an order never paid is released after a while.
                PaymentCheckout checkout;
                try
                {
                    checkout = await payments!.CreateCheckoutAsync(order, customer, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // The gateway couldn't start the payment (down, or refused the checkout): give the stock back now
                    // rather than holding it until the unpaid order expires, and let the shopper try again.
                    dbContext.ClearChangeTracker();
                    await UpdateOrderStatusAsync(order.Id, nameof(OrderStatus.Cancelled), CancellationToken.None);
                    throw ex as PaymentUnavailableException
                        ?? new PaymentUnavailableException("We couldn't start the payment just now. Please try again in a moment.", ex);
                }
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

        /// <summary>
        /// Runs an operation that changes stock, again from a fresh read when the stock changed between its read and its
        /// save (Inventory's row version). The retry re-checks stock, so an order that lost the race for the last unit
        /// gets "just sold out", while one that only clashed with another sale goes through.
        /// </summary>
        private async Task<T> WithStockRetryAsync<T>(Func<Task<T>> operation, CancellationToken cancellationToken)
        {
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    return await operation();
                }
                catch (DbUpdateConcurrencyException)
                {
                    dbContext.ClearChangeTracker();
                    if (attempt == StockConflictException.MaxAttempts)
                    {
                        throw new StockConflictException(StockConflictException.Busy);
                    }
                    await Task.Delay(StockConflictException.RetryDelay(attempt), cancellationToken);
                }
            }
        }

        private static string NotEnoughStock(ProductVariant variant, int available) =>
            available <= 0
                ? $"Sorry, {variant.Product.Name} ({BuildVariationLabel(variant)}) just sold out."
                : $"Sorry, only {available} of {variant.Product.Name} ({BuildVariationLabel(variant)}) left.";

        /// <summary>Everything up to and including the save: checks, stock taken, customer found or created.</summary>
        private async Task<(Order Order, Customer Customer, string? PaymentProvider)> SaveNewOrderAsync(
            CreateOrderRequest request, CancellationToken cancellationToken)
        {
            // Checked first, like the address below: a bad phone number shouldn't come back as "sold out".
            var phone = PhoneNumbers.Normalise(request.Phone);

            // Checked first: a missing address shouldn't come back as "sold out". No settings row = both offered.
            var offers = await dbContext.StoreSettings.AsNoTracking()
                .Select(s => new { s.OffersCollection, s.OffersDelivery })
                .FirstOrDefaultAsync(cancellationToken);
            var (fulfilmentMethod, deliveryAddress, fulfilmentNote) =
                FulfilmentRules.Resolve(request.Fulfilment, offers?.OffersCollection ?? true, offers?.OffersDelivery ?? true);

            // A store with a payment gateway connected takes payment through the one the shopper chose (its first
            // when they didn't); without one, orders are test orders. Checked before stock too.
            var paymentProvider = payments is null ? null : await payments.ResolveProviderAsync(request.PaymentProvider, cancellationToken);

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
                    throw new StockConflictException(NotEnoughStock(variant, availableQuantity));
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
            // The latest number they gave; the order keeps its own copy below.
            customer.Phone = phone;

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
                FulfilmentMethod = fulfilmentMethod,
                DeliveryAddress = deliveryAddress,
                FulfilmentNote = fulfilmentNote,
                Phone = phone,
                Channel = SalesChannels.FromTag(request.Channel),
                CreatedAt = now,
                UpdatedAt = now,
                Items = orderItems,
            };

            dbContext.Orders.Add(order);
            // One save, so a lost race undoes the whole order: no stock taken, no order row.
            await dbContext.SaveChangesAsync(cancellationToken);
            return (order, customer, paymentProvider);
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

            // Revenue counts what the store actually took: not cancelled orders, nor ones still waiting for payment.
            var completed = orders
                .Where(o => o.Status != OrderStatus.Cancelled && o.PaymentStatus != PaymentStatus.AwaitingPayment)
                .ToList();

            var ordersByStatus = orders
                .GroupBy(o => o.Status.ToString())
                .ToDictionary(g => g.Key, g => g.Count());

            // Every channel appears, in the enum's order, so a summary reads the same from store to store.
            var channels = Enum.GetValues<SalesChannel>();
            var ordersByChannel = channels.ToDictionary(c => c.ToString(), c => completed.Count(o => o.Channel == c));
            var revenueByChannel = channels.ToDictionary(c => c.ToString(), c => completed.Where(o => o.Channel == c).Sum(o => o.TotalAmount));

            return new SalesSummaryDto(orders.Count, completed.Sum(o => o.TotalAmount), ordersByStatus, ordersByChannel, revenueByChannel);
        }

        public async Task<OrderDto> UpdateOrderStatusAsync(Guid id, string statusValue, CancellationToken cancellationToken = default)
        {
            if (!Enum.TryParse<OrderStatus>(statusValue, ignoreCase: true, out var newStatus))
            {
                throw new ValidationException($"'{statusValue}' is not a valid order status.");
            }

            // Cancelling gives stock back and reopening takes it again, so this races orders like checkout does. A retry
            // also re-reads the order: if someone else cancelled it in the meantime (the shopper's cancelled page and the
            // unpaid-order job can both release it), the retry finds it already cancelled and gives nothing back twice.
            return await WithStockRetryAsync(() => SaveOrderStatusAsync(id, newStatus, cancellationToken), cancellationToken);
        }

        private async Task<OrderDto> SaveOrderStatusAsync(Guid id, OrderStatus newStatus, CancellationToken cancellationToken)
        {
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
                        throw new StockConflictException(
                            $"Can't reopen this order: {item.ProductVariant.Product.Name} ({BuildVariationLabel(item.ProductVariant)}) has {available} left and the order needs {item.Quantity}.");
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
                order.PaidAt,
                Fulfilment: order.FulfilmentMethod is { } method
                    ? new OrderFulfilmentDto(
                        method.ToString(),
                        order.DeliveryAddress is { } address ? FulfilmentRules.ToDto(address) : null,
                        order.FulfilmentNote)
                    : null,
                FulfilmentStatus: order.FulfilmentStatus.ToString(),
                TrackingNumber: order.TrackingNumber,
                TrackingUrl: order.TrackingUrl,
                FulfilmentUpdatedAt: order.FulfilmentUpdatedAt,
                CustomerPhone: order.Phone,
                PaymentProvider: order.PaymentProvider,
                Channel: order.Channel.ToString()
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
