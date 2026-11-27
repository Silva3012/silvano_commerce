using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SilvanoCommerce.Application.Payments;
using SilvanoCommerce.Infrastructure.Payments;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    /// <summary>
    /// Yoco's Checkout API and webhook rules. The webhook signature below was computed independently in Node
    /// (crypto.createHmac over "{id}.{timestamp}.{body}" with the base64 secret after "whsec_", the Standard Webhooks
    /// scheme Yoco uses), not by the code under test. Yoco's API is faked; no database or network needed.
    /// </summary>
    public class YocoGatewayTests
    {
        private const string Secret = "whsec_c2lsdmFuby15b2NvLXRlc3Qtc2lnbmluZy1rZXktMDE=";
        private const string WebhookId = "evt_2Lq8Xc3Yk9";
        private const string Timestamp = "1764072000"; // 2025-11-25 12:00:00 UTC
        private const string Signature = "v1,jNLlOVpxdi9QNKVnycRQRc3BtHMjRiVOLkyDwmPvteU=";
        private const string Body =
            """{"id":"evt_2Lq8Xc3Yk9","type":"payment.succeeded","createdDate":"2025-11-25T12:00:00.000Z","payload":{"id":"p_8xQ2","type":"payment","createdDate":"2025-11-25T12:00:00.000Z","amount":179800,"currency":"ZAR","status":"succeeded","mode":"test","metadata":{"checkoutId":"ch_Abc123","orderId":"7508544f-9b0d-4358-ba12-6edeb2a52ece"}}}""";

        private static readonly DateTimeOffset SentAt = DateTimeOffset.FromUnixTimeSeconds(1764072000);

        private class FixedClock(DateTimeOffset now) : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => now;
        }

        /// <summary>Answers each call with the next scripted response and records what was sent.</summary>
        public class FakeYoco : HttpMessageHandler
        {
            public List<(HttpMethod Method, string Path, string? Authorization, string? IdempotencyKey, string Body)> Requests { get; } = [];
            public Func<HttpRequestMessage, HttpResponseMessage> Respond { get; set; } = request => request.RequestUri!.AbsolutePath switch
            {
                "/api/webhooks" => Json(HttpStatusCode.OK, """{"id":"wh_123","name":"Silvano Commerce","url":"https://api.test/n","mode":"test","secret":"whsec_c2VjcmV0"}"""),
                "/api/checkouts" => Json(HttpStatusCode.OK, """{"id":"ch_Abc123","redirectUrl":"https://c.yoco.com/checkout/ch_Abc123","status":"created"}"""),
                _ => new HttpResponseMessage(HttpStatusCode.NoContent),
            };

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests.Add((
                    request.Method,
                    request.RequestUri!.AbsolutePath,
                    request.Headers.Authorization?.ToString(),
                    request.Headers.TryGetValues("Idempotency-Key", out var keys) ? keys.Single() : null,
                    request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken)));
                return Respond(request);
            }

            public static HttpResponseMessage Json(HttpStatusCode status, string json) =>
                new(status) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };
        }

        private static (YocoGateway Gateway, FakeYoco Yoco) Gateway(DateTimeOffset? now = null)
        {
            var yoco = new FakeYoco();
            return (new YocoGateway(new HttpClient(yoco), Options.Create(new YocoOptions()), new FixedClock(now ?? SentAt.AddSeconds(20))), yoco);
        }

        private static GatewayCredentials Connected(string webhookSecret = Secret) =>
            new(new Dictionary<string, string> { ["secretKey"] = "sk_test_9f8e7d6c5b4a", ["webhookSecret"] = webhookSecret, ["keyEnding"] = "5b4a" });

        private static GatewayNotification Notification(
            string body = Body, string id = WebhookId, string timestamp = Timestamp, string signature = Signature) =>
            new(body, new Dictionary<string, string>
            {
                ["webhook-id"] = id,
                ["webhook-timestamp"] = timestamp,
                ["webhook-signature"] = signature,
            });

        [Fact]
        public async Task Connecting_RegistersAWebhook_WithTheStoresKey_AndKeepsItsSecret()
        {
            var (gateway, yoco) = Gateway();

            var connection = await gateway.ConnectAsync(
                new Dictionary<string, string?> { ["secretKey"] = " sk_test_9f8e7d6c5b4a " }, "https://api.test/api/payment-notifications/yoco");

            var request = Assert.Single(yoco.Requests);
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/api/webhooks", request.Path);
            Assert.Equal("Bearer sk_test_9f8e7d6c5b4a", request.Authorization);
            using var sent = JsonDocument.Parse(request.Body);
            Assert.Equal("https://api.test/api/payment-notifications/yoco", sent.RootElement.GetProperty("url").GetString());
            Assert.Equal("wh_123", connection.WebhookId);
            Assert.Equal("whsec_c2VjcmV0", connection.Secrets["webhookSecret"]);
            Assert.Equal("sk_test_9f8e7d6c5b4a", connection.Secrets["secretKey"]);
            Assert.Equal("5b4a", connection.Settings["keyEnding"]);
            Assert.DoesNotContain(connection.Settings.Values, v => v.Contains("sk_test_"));
        }

        [Fact]
        public async Task LiveKeys_AreRefused_DuringTheBeta_WithoutCallingYoco()
        {
            var (gateway, yoco) = Gateway();

            var ex = await Assert.ThrowsAsync<ValidationException>(() =>
                gateway.ConnectAsync(new Dictionary<string, string?> { ["secretKey"] = "sk_live_9f8e7d6c5b4a" }, "https://api.test/n"));

            Assert.Contains("test keys", ex.Message);
            Assert.Empty(yoco.Requests);
        }

        [Theory]
        [InlineData("")]
        [InlineData("pk_test_9f8e7d6c5b4a")]
        [InlineData("sk_test_has space")]
        public async Task SomethingThatIsntATestSecretKey_IsRefused(string key)
        {
            var (gateway, yoco) = Gateway();

            await Assert.ThrowsAsync<ValidationException>(() =>
                gateway.ConnectAsync(new Dictionary<string, string?> { ["secretKey"] = key }, "https://api.test/n"));
            Assert.Empty(yoco.Requests);
        }

        [Fact]
        public async Task AKeyYocoRefuses_IsReportedToTheOwner()
        {
            var (gateway, yoco) = Gateway();
            yoco.Respond = _ => FakeYoco.Json(HttpStatusCode.Unauthorized, """{"errorCode":"unauthorized","errorMessage":"Invalid key"}""");

            var ex = await Assert.ThrowsAsync<ValidationException>(() =>
                gateway.ConnectAsync(new Dictionary<string, string?> { ["secretKey"] = "sk_test_wrong" }, "https://api.test/n"));

            Assert.Contains("didn't accept that secret key", ex.Message);
        }

        [Fact]
        public async Task AWebhookUrlYocoRefuses_ShowsYocosReason()
        {
            var (gateway, yoco) = Gateway();
            yoco.Respond = _ => FakeYoco.Json(HttpStatusCode.BadRequest, """{"errorCode":"invalid_url","errorMessage":"url must be https"}""");

            var ex = await Assert.ThrowsAsync<ValidationException>(() =>
                gateway.ConnectAsync(new Dictionary<string, string?> { ["secretKey"] = "sk_test_9f8e7d6c5b4a" }, "http://localhost:5172/n"));

            Assert.Contains("url must be https", ex.Message);
        }

        [Fact]
        public async Task Disconnecting_DeletesTheWebhook()
        {
            var (gateway, yoco) = Gateway();

            await gateway.DisconnectAsync(Connected(), "wh_123");

            var request = Assert.Single(yoco.Requests);
            Assert.Equal(HttpMethod.Delete, request.Method);
            Assert.Equal("/api/webhooks/wh_123", request.Path);
            Assert.Equal("Bearer sk_test_9f8e7d6c5b4a", request.Authorization);
        }

        [Fact]
        public async Task ACheckout_IsCreatedInCents_OncePerOrder_AndSendsTheShopperToYocosPage()
        {
            var (gateway, yoco) = Gateway();
            var orderId = Guid.Parse("7508544f-9b0d-4358-ba12-6edeb2a52ece");

            var checkout = await gateway.CreateCheckoutAsync(new PaymentRequest(
                orderId, 1798.00m, "Order 7508544f from Crumb & Co", "Thandi Shopper", "thandi@example.com",
                new PaymentUrls("https://shop.test/complete", "https://shop.test/cancelled", "https://api.test/n"), Connected()));

            Assert.Equal(PaymentCheckout.Redirect, checkout.Method);
            Assert.Equal("https://c.yoco.com/checkout/ch_Abc123", checkout.ActionUrl);
            Assert.Equal("ch_Abc123", checkout.CheckoutId);
            Assert.Empty(checkout.Fields);
            var request = Assert.Single(yoco.Requests);
            Assert.Equal("/api/checkouts", request.Path);
            Assert.Equal(orderId.ToString(), request.IdempotencyKey);
            using var sent = JsonDocument.Parse(request.Body);
            Assert.Equal(179800, sent.RootElement.GetProperty("amount").GetInt64());
            Assert.Equal("ZAR", sent.RootElement.GetProperty("currency").GetString());
            Assert.Equal("https://shop.test/complete", sent.RootElement.GetProperty("successUrl").GetString());
            Assert.Equal("https://shop.test/cancelled", sent.RootElement.GetProperty("cancelUrl").GetString());
            Assert.Equal(orderId.ToString(), sent.RootElement.GetProperty("metadata").GetProperty("orderId").GetString());
        }

        [Fact]
        public async Task AnAmountUnderYocosMinimum_IsRefusedWithoutCallingYoco()
        {
            var (gateway, yoco) = Gateway();

            await Assert.ThrowsAsync<PaymentUnavailableException>(() => gateway.CreateCheckoutAsync(new PaymentRequest(
                Guid.NewGuid(), 1.99m, "Order", "T", "t@example.com", new PaymentUrls("https://a", "https://b", "https://c"), Connected())));
            Assert.Empty(yoco.Requests);
        }

        [Fact]
        public async Task YocoFailingToCreateTheCheckout_MeansThePaymentIsUnavailable()
        {
            var (gateway, yoco) = Gateway();
            yoco.Respond = _ => FakeYoco.Json(HttpStatusCode.InternalServerError, "{}");

            await Assert.ThrowsAsync<PaymentUnavailableException>(() => gateway.CreateCheckoutAsync(new PaymentRequest(
                Guid.NewGuid(), 50m, "Order", "T", "t@example.com", new PaymentUrls("https://a", "https://b", "https://c"), Connected())));
        }

        [Fact]
        public void Identify_ReadsYocosCheckoutId_FromThePayload()
        {
            var (gateway, _) = Gateway();

            var subject = gateway.Identify(Notification());

            Assert.Equal("ch_Abc123", subject!.CheckoutId);
            Assert.Null(subject.OrderId);
        }

        [Fact]
        public async Task ASignedPaymentSucceeded_IsVerified_WithItsAmountInRand()
        {
            var (gateway, _) = Gateway();

            var result = await gateway.VerifyAsync(Notification(), Connected());

            Assert.True(result.Verified, result.RejectionReason);
            Assert.True(result.Completed);
            Assert.Equal(1798.00m, result.Amount);
            Assert.Equal("p_8xQ2", result.Reference);
        }

        [Fact]
        public async Task AnyOfSeveralSignatures_MayMatch_AsDuringASecretRotation()
        {
            var (gateway, _) = Gateway();

            var result = await gateway.VerifyAsync(Notification(signature: "v1,c29tZXRoaW5nIGVsc2U= " + Signature), Connected());

            Assert.True(result.Verified, result.RejectionReason);
        }

        public static TheoryData<string, GatewayNotification> Tampered => new()
        {
            { "amount changed", Notification(body: Body.Replace("179800", "100")) },
            { "another checkout", Notification(body: Body.Replace("ch_Abc123", "ch_Other")) },
            { "another webhook id", Notification(id: "evt_other") },
            { "another timestamp", Notification(timestamp: "1764072001") },
            { "no signature", Notification(signature: "") },
            { "wrong version", Notification(signature: Signature.Replace("v1,", "v2,")) },
        };

        [Theory]
        [MemberData(nameof(Tampered))]
        public async Task ATamperedWebhook_IsRejected(string change, GatewayNotification notification)
        {
            var (gateway, _) = Gateway();

            var result = await gateway.VerifyAsync(notification, Connected());

            Assert.False(result.Verified, change);
        }

        [Fact]
        public async Task AWebhookSignedWithAnotherStoresSecret_IsRejected()
        {
            var (gateway, _) = Gateway();

            var result = await gateway.VerifyAsync(Notification(), Connected(webhookSecret: "whsec_YW5vdGhlci1zdG9yZXMtc2VjcmV0"));

            Assert.False(result.Verified);
        }

        [Fact]
        public async Task AnOldWebhook_IsRejected_AsAPossibleReplay()
        {
            var (gateway, _) = Gateway(now: SentAt.AddMinutes(10));

            var result = await gateway.VerifyAsync(Notification(), Connected());

            Assert.False(result.Verified);
            Assert.Contains("replay", result.RejectionReason);
        }

        [Fact]
        public async Task ALivePayment_IsRejected_DuringTheBeta()
        {
            var body = Body.Replace("\"mode\":\"test\"", "\"mode\":\"live\"");
            var key = Convert.FromBase64String(Secret["whsec_".Length..]);
            var (gateway, _) = Gateway();

            var result = await gateway.VerifyAsync(
                Notification(body: body, signature: "v1," + YocoGateway.Sign(key, WebhookId, Timestamp, body)), Connected());

            Assert.False(result.Verified);
        }

        [Fact]
        public async Task AFailedPayment_IsVerifiedButNotCompleted()
        {
            var body = Body.Replace("payment.succeeded", "payment.failed");
            var key = Convert.FromBase64String(Secret["whsec_".Length..]);
            var (gateway, _) = Gateway();

            var result = await gateway.VerifyAsync(
                Notification(body: body, signature: "v1," + YocoGateway.Sign(key, WebhookId, Timestamp, body)), Connected());

            Assert.True(result.Verified);
            Assert.False(result.Completed);
        }
    }
}
