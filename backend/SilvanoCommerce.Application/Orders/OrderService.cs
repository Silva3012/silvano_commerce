using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Orders
{
    public class OrderService(IAppDbContext dbContext)
    {
        public async Task<OrderDto> CreateOrderAsync(CreateOrderRequest request, CancellationToken cancellationToken = default)
        {
            var orderItems = new List<OrderItem>();

            foreach (var itemRequest in request.Items)
            {
                var variant = await dbContext.ProductVariants
                    .Include(v => v.Product)
                    .Include(v => v.Inventory)
                    .SingleOrDefaultAsync(v => v.Id == itemRequest.ProductVariantId && v.IsActive, cancellationToken)
                    ?? throw new ValidationException($"Product variant '{itemRequest.ProductVariantId}' does not exist or is not active.");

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

            var now = DateTime.UtcNow;
            var order = new Order
            {
                Id = Guid.NewGuid(),
                Customer = customer,
                CustomerId = customer.Id,
                Status = OrderStatus.Pending,
                TotalAmount = orderItems.Sum(i => i.Subtotal),
                CreatedAt = now,
                UpdatedAt = now,
                Items = orderItems,
            };

            dbContext.Orders.Add(order);
            await dbContext.SaveChangesAsync(cancellationToken);

            return ToDto(order, customer);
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
                )).ToList()
            );
        }

        private static string BuildVariationLabel(ProductVariant variant)
        {
            var parts = new[] { variant.Length, variant.Colour, variant.Texture }
                .Where(p => !string.IsNullOrWhiteSpace(p));
            var label = string.Join(" / ", parts);
            return string.IsNullOrEmpty(label) ? variant.Sku : label;
        }
    }
}
