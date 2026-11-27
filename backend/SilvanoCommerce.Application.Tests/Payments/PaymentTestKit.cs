using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Application.Payments;
using SilvanoCommerce.Application.Tests.Accounts;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Payments
{
    /// <summary>The real order and payment services over an in-memory store, with two scripted gateways.</summary>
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
        /// A scripted gateway. Notifications are form bodies: "order" (or "checkout" for a gateway that confirms by its
        /// own checkout id), "amount", "status" (COMPLETE or anything else) and "valid" (true unless "false").
        /// Connecting needs "account" and "key" ("wrong" is refused, as a gateway would refuse a bad key).
        /// </summary>
        public class FakeGateway(string provider, bool confirmsByCheckoutId) : IPaymentGateway
        {
            public string Provider => provider;
            public string DisplayName => provider + " (test)";
            public List<PaymentRequest> Checkouts { get; } = [];
            public List<GatewayCredentials> VerifiedWith { get; } = [];
            public List<(GatewayCredentials Credentials, string? WebhookId)> Disconnected { get; } = [];
            public List<string> NotifyUrls { get; } = [];
            /// <summary>Set to make the next checkouts fail, as a gateway that's down would.</summary>
            public bool FailCheckouts { get; set; }
            private int _webhooks;

            public IReadOnlyList<CredentialField> CredentialFields { get; } =
            [
                new("account", "Account", Secret: false, Required: true),
                new("key", "Key", Secret: true, Required: true),
            ];

            public Task<GatewayConnection> ConnectAsync(IReadOnlyDictionary<string, string?> values, string notifyUrl, CancellationToken cancellationToken = default)
            {
                var account = values.GetValueOrDefault("account");
                var key = values.GetValueOrDefault("key");
                if (string.IsNullOrWhiteSpace(account) || string.IsNullOrWhiteSpace(key) || key == "wrong")
                {
                    throw new ValidationException($"{provider} didn't accept that key.");
                }
                NotifyUrls.Add(notifyUrl);
                var secrets = new Dictionary<string, string> { ["key"] = key };
                string? webhookId = null;
                if (confirmsByCheckoutId)
                {
                    webhookId = $"wh-{++_webhooks}";
                    secrets["webhookSecret"] = $"whsec-{_webhooks}";
                }
                return Task.FromResult(new GatewayConnection(new Dictionary<string, string> { ["account"] = account.Trim() }, secrets, webhookId));
            }

            public Task DisconnectAsync(GatewayCredentials credentials, string? webhookId, CancellationToken cancellationToken = default)
            {
                Disconnected.Add((credentials, webhookId));
                return Task.CompletedTask;
            }

            public Task<PaymentCheckout> CreateCheckoutAsync(PaymentRequest request, CancellationToken cancellationToken = default)
            {
                if (FailCheckouts)
                {
                    throw new HttpRequestException($"{provider} is down");
                }
                Checkouts.Add(request);
                return Task.FromResult(confirmsByCheckoutId
                    ? new PaymentCheckout(Provider, $"https://{provider.ToLowerInvariant()}.test/pay/chk-{request.OrderId:N}", [], PaymentCheckout.Redirect, $"chk-{request.OrderId:N}")
                    : new PaymentCheckout(Provider, "https://gateway.test/pay", [new PaymentField("m_payment_id", request.OrderId.ToString())]));
            }

            public NotificationSubject? Identify(GatewayNotification notification)
            {
                var fields = Parse(notification.Body);
                if (fields.GetValueOrDefault("checkout") is { Length: > 0 } checkout)
                {
                    return new NotificationSubject(null, checkout);
                }
                return Guid.TryParse(fields.GetValueOrDefault("order"), out var id) ? new NotificationSubject(id, null) : null;
            }

            public Task<PaymentNotification> VerifyAsync(GatewayNotification notification, GatewayCredentials credentials, CancellationToken cancellationToken = default)
            {
                VerifiedWith.Add(credentials);
                var fields = Parse(notification.Body);
                if (fields.GetValueOrDefault("valid") == "false")
                {
                    return Task.FromResult(PaymentNotification.Rejected("bad signature"));
                }
                return Task.FromResult(new PaymentNotification(
                    true,
                    Guid.TryParse(fields.GetValueOrDefault("order"), out var id) ? id : null,
                    decimal.Parse(fields["amount"], System.Globalization.CultureInfo.InvariantCulture),
                    fields.GetValueOrDefault("status") == "COMPLETE",
                    $"{provider.ToLowerInvariant()}-123",
                    null));
            }

            private static Dictionary<string, string> Parse(string body) =>
                body.Split('&', StringSplitOptions.RemoveEmptyEntries)
                    .Select(p => p.Split('=', 2))
                    .ToDictionary(p => p[0], p => p.Length > 1 ? Uri.UnescapeDataString(p[1]) : "");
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
        /// <summary>Like PayFast: a form post, confirmed by our order id.</summary>
        public FakeGateway Gateway { get; } = new(PaymentProviders.PayFast, confirmsByCheckoutId: false);
        /// <summary>Like Yoco: a redirect to a checkout created server-side, confirmed by its checkout id, with a webhook.</summary>
        public FakeGateway CheckoutGateway { get; } = new(PaymentProviders.Yoco, confirmsByCheckoutId: true);
        public RecordingOutbox Outbox { get; } = new();

        public PaymentGatewayRegistry Registry() => new([Gateway, CheckoutGateway]);

        public PaymentConnectionService Connections() =>
            new(Db, Protector, Registry(), new FakeLinks(), NullLogger<PaymentConnectionService>.Instance);

        /// <summary>A store's own account with the PayFast-like gateway, as an owner would enter it.</summary>
        public static readonly Dictionary<string, string?> SandboxAccount = new() { ["account"] = "10012345", ["key"] = "a1b2c3d4e5f6g" };

        public Task<PaymentSettingsDto> ConnectPayFastAsync() => Connections().ConnectAsync(PaymentProviders.PayFast, SandboxAccount);

        public Task<PaymentSettingsDto> ConnectYocoAsync() =>
            Connections().ConnectAsync(PaymentProviders.Yoco, new Dictionary<string, string?> { ["account"] = "yoco-shop", ["key"] = "sk_test_abc" });

        /// <summary>Checks an adapter was handed exactly the store's decrypted values.</summary>
        public static void AssertCredentials(IReadOnlyDictionary<string, string?> expected, GatewayCredentials actual)
        {
            Assert.Equal(
                expected.OrderBy(v => v.Key).Select(v => $"{v.Key}={v.Value}"),
                actual.Values.Where(v => expected.ContainsKey(v.Key)).OrderBy(v => v.Key).Select(v => $"{v.Key}={v.Value}"));
        }

        private OrderNotificationService Notifications() =>
            new(Db, Accounts.Tenant, Outbox, new AccountTestKit.FakeLinks(), new AccountTestKit.FakeOrderStatusKeys(),
                NullLogger<OrderNotificationService>.Instance);

        public OrderService Orders() =>
            new(Db, Notifications(), new PaymentCheckoutService(Db, Accounts.Tenant, Connections(), Registry(), new FakeLinks()));

        public PaymentService Payments() => new(
            Db, Accounts.Tenant, Connections(), Registry(), Orders(), TimeProvider.System, NullLogger<PaymentService>.Instance, Notifications());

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

        public async Task<OrderDto> PlaceOrderAsync(ProductVariant variant, int quantity = 2, string? paymentProvider = null)
        {
            var order = await Orders().CreateOrderAsync(
                new CreateOrderRequest("Thandi Shopper", "thandi@example.com", [new CreateOrderItemRequest(variant.Id, quantity)], "082 123 4567",
                    PaymentProvider: paymentProvider));
            // The real DbContext stamps new rows with the current store; the in-memory test context doesn't, and
            // payment notifications find their store from the order.
            var row = await Db.Orders.SingleAsync(o => o.Id == order.Id);
            row.StoreId = Accounts.Tenant.StoreId!.Value;
            await Db.SaveChangesAsync();
            return order;
        }

        /// <summary>A notification naming our order id (PayFast-like).</summary>
        public static GatewayNotification Notification(Guid orderId, decimal amount, string status = "COMPLETE", bool valid = true) =>
            Body($"order={orderId}", amount, status, valid);

        /// <summary>A notification naming the gateway's checkout id (Yoco-like).</summary>
        public static GatewayNotification CheckoutNotification(string checkoutId, decimal amount, string status = "COMPLETE", bool valid = true) =>
            Body($"checkout={Uri.EscapeDataString(checkoutId)}", amount, status, valid);

        private static GatewayNotification Body(string subject, decimal amount, string status, bool valid) =>
            new($"{subject}&amount={amount.ToString(System.Globalization.CultureInfo.InvariantCulture)}&status={status}&valid={(valid ? "true" : "false")}",
                new Dictionary<string, string>());

        public async Task<int> StockAsync(Guid variantId) =>
            (await Db.Inventories.AsNoTracking().SingleAsync(i => i.ProductVariantId == variantId)).Quantity;
    }
}
