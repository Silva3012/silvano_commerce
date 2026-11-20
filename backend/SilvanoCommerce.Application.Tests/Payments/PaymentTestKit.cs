using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Application.Payments;
using SilvanoCommerce.Application.Tests.Accounts;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Tests.Payments
{
    /// <summary>The real order and payment services over an in-memory store, with a scripted gateway.</summary>
    public class PaymentTestKit
    {
        /// <summary>Reversible but visibly not the plaintext, so tests can tell a stored value was encrypted.</summary>
        public class FakeProtector : ISecretProtector
        {
            public string Protect(string plaintext) => "protected:" + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(plaintext));
            public string Unprotect(string protectedValue) =>
                System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(protectedValue["protected:".Length..]));
        }

        public class FakeLinks : IPaymentLinks
        {
            public string CheckoutComplete(string storeSlug, Guid orderId) => $"https://shop.test/s/{storeSlug}/checkout/complete?order={orderId}";
            public string CheckoutCancelled(string storeSlug, Guid orderId) => $"https://shop.test/s/{storeSlug}/checkout/cancelled?order={orderId}";
            public string Notify(string provider) => $"https://api.test/api/payment-notifications/{provider.ToLowerInvariant()}";
        }

        /// <summary>
        /// Notifications are plain field lists: "order", "amount", "status" (COMPLETE or anything else) and "valid"
        /// (true unless set to "false"). Records the credentials it was asked to verify with.
        /// </summary>
        public class FakeGateway : IPaymentGateway
        {
            public string Provider => PaymentSettingsService.PayFast;
            public List<PaymentRequest> Checkouts { get; } = [];
            public List<GatewayCredentials> VerifiedWith { get; } = [];

            public PaymentCheckout CreateCheckout(PaymentRequest request)
            {
                Checkouts.Add(request);
                return new PaymentCheckout(Provider, "https://gateway.test/pay", [new PaymentField("m_payment_id", request.OrderId.ToString())]);
            }

            public Guid? ReadOrderId(IReadOnlyList<KeyValuePair<string, string>> notification) =>
                Guid.TryParse(Field(notification, "order"), out var id) ? id : null;

            public Task<PaymentNotification> VerifyAsync(IReadOnlyList<KeyValuePair<string, string>> notification, GatewayCredentials credentials, CancellationToken cancellationToken = default)
            {
                VerifiedWith.Add(credentials);
                if (Field(notification, "valid") == "false")
                {
                    return Task.FromResult(PaymentNotification.Rejected("bad signature"));
                }
                return Task.FromResult(new PaymentNotification(
                    true,
                    ReadOrderId(notification),
                    decimal.Parse(Field(notification, "amount")!, System.Globalization.CultureInfo.InvariantCulture),
                    Field(notification, "status") == "COMPLETE",
                    "pf-123",
                    null));
            }

            private static string? Field(IReadOnlyList<KeyValuePair<string, string>> fields, string name) =>
                fields.FirstOrDefault(f => f.Key == name).Value;
        }

        public class RecordingOutbox : IEmailOutbox
        {
            public List<EmailMessage> Queued { get; } = [];
            public bool TryEnqueue(EmailMessage message)
            {
                Queued.Add(message);
                return true;
            }
        }

        public AccountTestKit Accounts { get; } = new();
        public TestDbContext Db => Accounts.Db;
        public FakeProtector Protector { get; } = new();
        public FakeGateway Gateway { get; } = new();
        public RecordingOutbox Outbox { get; } = new();

        public PaymentSettingsService Settings() => new(Db, Protector);

        /// <summary>A store's own PayFast sandbox account, as an owner would enter it.</summary>
        public static readonly GatewayCredentials SandboxAccount = new("10012345", "a1b2c3d4e5f6g", "test-passphrase");

        public Task<PaymentSettingsDto> ConnectPayFastAsync() =>
            Settings().SavePayFastAsync(new SavePayFastSettingsRequest(SandboxAccount.MerchantId, SandboxAccount.MerchantKey, SandboxAccount.Passphrase));

        private OrderNotificationService Notifications() =>
            new(Db, Accounts.Tenant, Outbox, new AccountTestKit.FakeLinks(), new AccountTestKit.FakeOrderStatusKeys(),
                NullLogger<OrderNotificationService>.Instance);

        public OrderService Orders() => new(Db, Notifications(), new PaymentCheckoutService(Db, Accounts.Tenant, Settings(), Gateway, new FakeLinks()));

        public PaymentService Payments() => new(
            Db, Accounts.Tenant, Settings(), Gateway, Orders(), TimeProvider.System, NullLogger<PaymentService>.Instance, Notifications());

        /// <summary>An open store (crumb-and-co) with a dress in stock, set as the current store.</summary>
        public async Task<(Store Store, ProductVariant Variant)> SeedStoreAsync(int stock = 5)
        {
            var (store, _) = await Accounts.AddStoreWithOwnerAsync();
            var category = new Category { Id = Guid.NewGuid(), Name = "Dresses", IsActive = true };
            var dress = new Product { Id = Guid.NewGuid(), Name = "Linen Wrap Dress", Category = category, CategoryId = category.Id, BasePrice = 899m, IsActive = true };
            var variant = new ProductVariant { Id = Guid.NewGuid(), Product = dress, ProductId = dress.Id, Sku = "LWD-SAN-M", Colour = "Sand", Size = "M", Price = 899m, IsActive = true };
            Db.Categories.Add(category);
            Db.Products.Add(dress);
            Db.ProductVariants.Add(variant);
            Db.Inventories.Add(new Inventory { Id = Guid.NewGuid(), ProductVariant = variant, ProductVariantId = variant.Id, Quantity = stock });
            await Db.SaveChangesAsync();
            return (store, variant);
        }

        public async Task<OrderDto> PlaceOrderAsync(ProductVariant variant, int quantity = 2)
        {
            var order = await Orders().CreateOrderAsync(
                new CreateOrderRequest("Thandi Shopper", "thandi@example.com", [new CreateOrderItemRequest(variant.Id, quantity)], "082 123 4567"));
            // The real DbContext stamps new rows with the current store; the in-memory test context doesn't, and
            // payment notifications find their store from the order.
            var row = await Db.Orders.SingleAsync(o => o.Id == order.Id);
            row.StoreId = Accounts.Tenant.StoreId!.Value;
            await Db.SaveChangesAsync();
            return order;
        }

        public static List<KeyValuePair<string, string>> Notification(Guid orderId, decimal amount, string status = "COMPLETE", bool valid = true) =>
        [
            new("order", orderId.ToString()),
            new("amount", amount.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new("status", status),
            new("valid", valid ? "true" : "false"),
        ];

        public async Task<int> StockAsync(Guid variantId) =>
            (await Db.Inventories.AsNoTracking().SingleAsync(i => i.ProductVariantId == variantId)).Quantity;
    }
}
