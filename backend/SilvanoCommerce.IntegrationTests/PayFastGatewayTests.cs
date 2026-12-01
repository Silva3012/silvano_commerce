using System.Net;
using Microsoft.Extensions.Options;
using SilvanoCommerce.Application.Payments;
using SilvanoCommerce.Infrastructure.Payments;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    /// <summary>
    /// PayFast's signing rules, checked against signatures computed independently (a separate implementation of
    /// PayFast's PHP SDK rules: PHP urlencode, field order, passphrase last). No database or network needed.
    /// </summary>
    public class PayFastGatewayTests
    {
        private const string OrderId = "7508544f-9b0d-4358-ba12-6edeb2a52ece";
        // PayFast's published sample sandbox credentials, kept here only as fixed signing data for these checks.
        private static readonly GatewayCredentials TestMerchant = Credentials("10000100", "46f0cd694581a", "jt7NOE43FZPn");

        private static GatewayCredentials Credentials(string merchantId, string merchantKey, string? passphrase)
        {
            var values = new Dictionary<string, string> { ["merchantId"] = merchantId, ["merchantKey"] = merchantKey };
            if (passphrase is not null) values["passphrase"] = passphrase;
            return new GatewayCredentials(values);
        }

        // An ITN as PayFast posts it (form-encoded, fields in PayFast's order), signed with the test merchant's passphrase.
        private const string SignedItnBody =
            "m_payment_id=7508544f-9b0d-4358-ba12-6edeb2a52ece&pf_payment_id=1089250&payment_status=COMPLETE" +
            "&item_name=Order+7508544f+from+Crumb+%26+Co+%E2%80%93+caf%C3%A9&amount_gross=1798.00&amount_fee=-41.35" +
            "&amount_net=1756.65&name_first=Thandi&name_last=&email_address=thandi%40example.com&merchant_id=10000100" +
            "&signature=db6dce8a336f84a64b83690c64779480";

        private class FakePayFast(string answer) : HttpMessageHandler
        {
            public List<(Uri Uri, string Body)> Requests { get; } = [];

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests.Add((request.RequestUri!, await request.Content!.ReadAsStringAsync(cancellationToken)));
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer) };
            }
        }

        private static (PayFastGateway Gateway, FakePayFast PayFast) Gateway(string validateAnswer = "VALID")
        {
            var payFast = new FakePayFast(validateAnswer);
            return (new PayFastGateway(new HttpClient(payFast), Options.Create(new PayFastOptions())), payFast);
        }

        [Theory]
        [InlineData("First Name", "First+Name")]
        [InlineData("Order#123", "Order%23123")]
        [InlineData("https://a.test/x?y=1", "https%3A%2F%2Fa.test%2Fx%3Fy%3D1")]
        [InlineData("a-b_c.d~e*f", "a-b_c.d%7Ee%2Af")]
        [InlineData("café", "caf%C3%A9")]
        public void UrlEncode_MatchesPhpUrlencode(string value, string expected) =>
            Assert.Equal(expected, PayFastGateway.UrlEncode(value));

        [Fact]
        public void Checkout_IsASignedFormForPayFastsSandbox_InPayFastsFieldOrder()
        {
            var checkout = Gateway().Gateway.CreateCheckout(new PaymentRequest(
                Guid.Parse(OrderId),
                1798m,
                "Order 7508544f from Crumb & Co",
                "Thandi Shopper",
                "thandi@example.com",
                new PaymentUrls(
                    $"https://shop.test/s/crumb-and-co/checkout/complete?order={OrderId}",
                    $"https://shop.test/s/crumb-and-co/checkout/cancelled?order={OrderId}",
                    "https://api.test/api/payment-notifications/payfast"),
                TestMerchant));

            Assert.Equal("https://sandbox.payfast.co.za/eng/process", checkout.ActionUrl);
            Assert.Equal(
                ["merchant_id", "merchant_key", "return_url", "cancel_url", "notify_url", "name_first", "name_last",
                 "email_address", "m_payment_id", "amount", "item_name", "signature"],
                checkout.Fields.Select(f => f.Name));
            Assert.Equal("1798.00", checkout.Fields.Single(f => f.Name == "amount").Value);
            Assert.Equal("964ae9b34d28026fabef9ef17639bc48", checkout.Fields.Single(f => f.Name == "signature").Value);
        }

        [Fact]
        public void ParseForm_KeepsPayFastsFieldOrder_AndDecodesValues()
        {
            var fields = PayFastGateway.ParseForm(SignedItnBody);

            Assert.Equal("m_payment_id", fields[0].Key);
            Assert.Equal("signature", fields[^1].Key);
            Assert.Equal("Order 7508544f from Crumb & Co – café", fields.Single(f => f.Key == "item_name").Value);
            Assert.Equal("", fields.Single(f => f.Key == "name_last").Value);
        }

        [Fact]
        public async Task AGenuineItn_IsVerified_AfterPayFastConfirmsIt()
        {
            var (gateway, payFast) = Gateway();

            var result = await gateway.VerifyAsync(PayFastGateway.ParseForm(SignedItnBody), TestMerchant);

            Assert.True(result.Verified, result.RejectionReason);
            Assert.Equal(Guid.Parse(OrderId), result.OrderId);
            Assert.Equal(1798.00m, result.Amount);
            Assert.True(result.Completed);
            Assert.Equal("1089250", result.Reference);
            // PayFast is asked to confirm the same fields, without the passphrase or signature.
            var (uri, body) = Assert.Single(payFast.Requests);
            Assert.Equal("https://sandbox.payfast.co.za/eng/query/validate", uri.ToString());
            Assert.Equal(SignedItnBody[..SignedItnBody.IndexOf("&signature=", StringComparison.Ordinal)], body);
            Assert.DoesNotContain("passphrase", body);
        }

        [Fact]
        public async Task ATamperedItn_IsRejected_WithoutAskingPayFast()
        {
            var (gateway, payFast) = Gateway();

            var result = await gateway.VerifyAsync(PayFastGateway.ParseForm(SignedItnBody.Replace("amount_gross=1798.00", "amount_gross=1.00")), TestMerchant);

            Assert.False(result.Verified);
            Assert.Empty(payFast.Requests);
        }

        [Fact]
        public async Task AnItnSignedWithAnotherPassphrase_IsRejected()
        {
            var (gateway, _) = Gateway();

            var result = await gateway.VerifyAsync(PayFastGateway.ParseForm(SignedItnBody), Credentials("10000100", "46f0cd694581a", "something-else"));

            Assert.False(result.Verified);
        }

        [Fact]
        public async Task AnItnForAnotherMerchant_IsRejected()
        {
            var (gateway, _) = Gateway();

            var result = await gateway.VerifyAsync(PayFastGateway.ParseForm(SignedItnBody), Credentials("10099999", "46f0cd694581a", "jt7NOE43FZPn"));

            Assert.False(result.Verified);
        }

        [Fact]
        public async Task AnItnPayFastDoesNotConfirm_IsRejected()
        {
            var (gateway, _) = Gateway(validateAnswer: "INVALID");

            var result = await gateway.VerifyAsync(PayFastGateway.ParseForm(SignedItnBody), TestMerchant);

            Assert.False(result.Verified);
        }

        [Fact]
        public async Task Connecting_TidiesTheValues_AndSplitsSettingsFromSecrets()
        {
            var (gateway, payFast) = Gateway();

            var connection = await gateway.ConnectAsync(
                new Dictionary<string, string?> { ["merchantId"] = " 10012345 ", ["merchantKey"] = "abc123key", ["passphrase"] = " my secret phrase " },
                "https://api.test/api/payment-notifications/payfast");

            Assert.Equal("10012345", connection.Settings["merchantId"]);
            Assert.Equal("abc123key", connection.Secrets["merchantKey"]);
            Assert.Equal("my secret phrase", connection.Secrets["passphrase"]);
            Assert.Null(connection.WebhookId);
            Assert.Empty(payFast.Requests); // PayFast takes the notify URL on each checkout: nothing to set up.
        }

        [Fact]
        public async Task Connecting_WithoutAPassphrase_StoresNone()
        {
            var (gateway, _) = Gateway();

            var connection = await gateway.ConnectAsync(
                new Dictionary<string, string?> { ["merchantId"] = "10012345", ["merchantKey"] = "abc123key", ["passphrase"] = "  " }, "https://api.test/n");

            Assert.False(connection.Secrets.ContainsKey("passphrase"));
        }

        [Theory]
        [InlineData("", "abc123key")]
        [InlineData("1001-2345", "abc123key")]
        [InlineData("10012345", "")]
        [InlineData("10012345", "abc 123")]
        public async Task Connecting_RejectsMalformedCredentials(string merchantId, string merchantKey)
        {
            var (gateway, _) = Gateway();

            await Assert.ThrowsAsync<System.ComponentModel.DataAnnotations.ValidationException>(() => gateway.ConnectAsync(
                new Dictionary<string, string?> { ["merchantId"] = merchantId, ["merchantKey"] = merchantKey }, "https://api.test/n"));
        }

        [Fact]
        public async Task PayFastsSharedTestMerchant_IsRefused_SinceItNoLongerWorks()
        {
            var (gateway, _) = Gateway();

            var ex = await Assert.ThrowsAsync<System.ComponentModel.DataAnnotations.ValidationException>(() => gateway.ConnectAsync(
                new Dictionary<string, string?> { ["merchantId"] = "10000100", ["merchantKey"] = "46f0cd694581a", ["passphrase"] = "jt7NOE43FZPn" },
                "https://api.test/n"));

            Assert.Contains("your own free sandbox account", ex.Message);
        }

        [Fact]
        public void Identify_ReadsOurOrderId_FromTheRawItn()
        {
            var (gateway, _) = Gateway();

            var subject = gateway.Identify(new GatewayNotification(SignedItnBody, new Dictionary<string, string>()));

            Assert.Equal(Guid.Parse(OrderId), subject!.OrderId);
            Assert.Null(subject.CheckoutId);
        }
    }
}
