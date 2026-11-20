using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SilvanoCommerce.Application.Drops;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Marketing;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Application.Products;
using SilvanoCommerce.Application.Settings;
using SilvanoCommerce.Application.Tests.Accounts;
using SilvanoCommerce.Domain.Entities;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Marketing
{
    public class MarketingEmailTests
    {
        private class ManualClock(DateTimeOffset now) : TimeProvider
        {
            public DateTimeOffset Now { get; set; } = now;
            public override DateTimeOffset GetUtcNow() => Now;
        }

        /// <summary>A readable stand-in for the real (encrypted) tokens: "store.customer".</summary>
        private class FakeTokens : IUnsubscribeTokens
        {
            public string Create(Guid storeId, Guid customerId) => $"{storeId:N}.{customerId:N}";

            public bool TryRead(string token, out Guid storeId, out Guid customerId)
            {
                storeId = customerId = Guid.Empty;
                var parts = token.Split('.');
                return parts.Length == 2 && Guid.TryParse(parts[0], out storeId) && Guid.TryParse(parts[1], out customerId);
            }
        }

        private class FakeLinks : IMarketingLinks
        {
            public string Unsubscribe(string storeSlug, string token) => $"https://shop.test/s/{storeSlug}/unsubscribe?token={token}";
            public string UnsubscribeOneClick(string token) => $"https://api.test/api/unsubscribe/one-click?token={token}";
            public string Drop(string storeSlug, Guid dropId) => $"https://shop.test/s/{storeSlug}/drops/{dropId}";
        }

        private readonly AccountTestKit _kit = new();
        private readonly ManualClock _clock = new(new DateTimeOffset(2026, 11, 18, 10, 0, 0, TimeSpan.Zero));
        private readonly MarketingLimits _limits = new() { MaxRecipientsPerStorePerDay = 200 };
        private Store _store = null!;
        private Category? _category;

        private TestDbContext Db => _kit.Db;
        private AccountTestKit.RecordingEmailSender Email => _kit.Email;

        private MarketingMessageFactory Messages() => new(Db, _kit.Tenant, new StoreSettingsService(Db), new FakeLinks(), new FakeTokens());
        private MarketingEmailService Sut() => new(Db, new DropService(Db, new ProductService(Db)), Messages(), Email, _limits, _clock);
        private MarketingDispatchService Dispatch() => new(Db, _kit.Tenant, Messages(), Email, _clock, NullLogger<MarketingDispatchService>.Instance);
        private UnsubscribeService Unsubscribe() => new(Db, _kit.Tenant, new FakeTokens(), Messages(), _clock);

        private async Task StoreAsync()
        {
            (_store, _) = await _kit.AddStoreWithOwnerAsync("marula-lane");
        }

        private async Task<Customer> CustomerAsync(string email, bool consent)
        {
            var customer = new Customer
            {
                Id = Guid.NewGuid(), StoreId = _store.Id, Name = email.Split('@')[0], Email = email,
                MarketingConsentAt = consent ? _clock.GetUtcNow().UtcDateTime : null,
            };
            Db.Customers.Add(customer);
            await Db.SaveChangesAsync();
            return customer;
        }

        private async Task<ProductVariant> ProductAsync(string name, decimal price)
        {
            _category ??= new Category { Id = Guid.NewGuid(), Name = "Tickets", IsActive = true };
            var product = new Product { Id = Guid.NewGuid(), Name = name, Category = _category, BasePrice = price, IsActive = true };
            var variant = new ProductVariant { Id = Guid.NewGuid(), Product = product, Sku = $"SKU-{Guid.NewGuid():N}", Price = price, IsActive = true };
            Db.AddRange(product, variant, new Inventory { Id = Guid.NewGuid(), ProductVariant = variant, Quantity = 100 });
            await Db.SaveChangesAsync();
            return variant;
        }

        private Task<OrderDto> OrderAsync(ProductVariant variant, string email, bool consent) =>
            new OrderService(Db).CreateOrderAsync(
                new CreateOrderRequest(email.Split('@')[0], email, [new CreateOrderItemRequest(variant.Id, 1)], "082 123 4567", consent), CancellationToken.None);

        private static SendMarketingEmailRequest ToAll(string subject = "Winter sale", string body = "Everything is 20% off this weekend.") =>
            new("AllSubscribers", null, subject, body);

        private List<MarketingEmailRecipient> Recipients() => Db.MarketingEmailRecipients.AsNoTracking().ToList();

        // --- Who an email goes to ---

        [Fact]
        public async Task Queue_ToAllSubscribers_RecordsOnlyCustomersWhoAgreed()
        {
            await StoreAsync();
            await CustomerAsync("thandi@example.com", consent: true);
            await CustomerAsync("sipho@example.com", consent: false);
            await CustomerAsync("lerato@example.com", consent: true);

            var email = await Sut().QueueAsync(ToAll(), sentByUserId: null);

            Assert.Equal(2, email.Total);
            Assert.Equal(2, email.Waiting);
            Assert.Equal(["lerato@example.com", "thandi@example.com"], Recipients().Select(r => r.Email).OrderBy(e => e));
            Assert.Equal(2, (await Sut().CountAudienceAsync("AllSubscribers", null)).Count);
        }

        [Fact]
        public async Task Queue_ToADropsBuyers_RecordsOnlyBuyersWithACompletedOrderWhoAgreed()
        {
            await StoreAsync();
            var ga = await ProductAsync("General Admission", 150m);
            var other = await ProductAsync("Cap", 200m);
            var drop = await new DropService(Db, new ProductService(Db)).CreateAsync(new SaveDropRequest("Summer Sessions", null, null, null));
            await new DropService(Db, new ProductService(Db)).SetProductsAsync(drop.Id, new SetDropProductsRequest([ga.ProductId]));

            await OrderAsync(ga, "buyer-yes@example.com", consent: true);
            await OrderAsync(ga, "buyer-no@example.com", consent: false);
            var cancelled = await OrderAsync(ga, "cancelled@example.com", consent: true);
            await new OrderService(Db).UpdateOrderStatusAsync(cancelled.Id, "Cancelled", CancellationToken.None);
            await OrderAsync(other, "not-a-drop-buyer@example.com", consent: true);

            var email = await Sut().QueueAsync(new SendMarketingEmailRequest("DropBuyers", drop.Id, "See you there", "Doors at 8."), null);

            Assert.Equal(["buyer-yes@example.com"], Recipients().Select(r => r.Email));
            Assert.Equal("Summer Sessions", email.DropName);
            Assert.Equal("DropBuyers", email.Audience);
        }

        [Fact]
        public async Task Queue_RejectsAnEmptyAudience_AndInvalidInput_WithoutRecordingAnything()
        {
            await StoreAsync();
            await CustomerAsync("sipho@example.com", consent: false);

            var empty = await Assert.ThrowsAsync<ValidationException>(() => Sut().QueueAsync(ToAll(), null));
            Assert.Contains("Nobody to send to", empty.Message);

            await CustomerAsync("thandi@example.com", consent: true);
            await Assert.ThrowsAsync<ValidationException>(() => Sut().QueueAsync(ToAll(subject: "  "), null));
            await Assert.ThrowsAsync<ValidationException>(() => Sut().QueueAsync(ToAll(subject: new string('s', 151)), null));
            await Assert.ThrowsAsync<ValidationException>(() => Sut().QueueAsync(ToAll(body: " "), null));
            await Assert.ThrowsAsync<ValidationException>(() => Sut().QueueAsync(ToAll(body: new string('b', 5001)), null));
            await Assert.ThrowsAsync<ValidationException>(() => Sut().QueueAsync(new SendMarketingEmailRequest("Everyone", null, "Hi", "Hi"), null));
            await Assert.ThrowsAsync<ValidationException>(() => Sut().QueueAsync(new SendMarketingEmailRequest("DropBuyers", null, "Hi", "Hi"), null));
            await Assert.ThrowsAsync<ValidationException>(() => Sut().QueueAsync(new SendMarketingEmailRequest("DropBuyers", Guid.NewGuid(), "Hi", "Hi"), null));

            Assert.Empty(Db.MarketingEmails);
        }

        [Fact]
        public async Task Queue_KeepsEachStoreWithinItsDailyLimit_CountedOverTheLast24Hours()
        {
            _limits.MaxRecipientsPerStorePerDay = 3;
            await StoreAsync();
            await CustomerAsync("a@example.com", consent: true);
            await CustomerAsync("b@example.com", consent: true);

            await Sut().QueueAsync(ToAll(), null);                       // 2 of 3 used
            Assert.Equal(1, (await Sut().CountAudienceAsync("AllSubscribers", null)).RemainingToday);
            var over = await Assert.ThrowsAsync<ValidationException>(() => Sut().QueueAsync(ToAll(), null));
            Assert.Contains("1 more", over.Message);

            _clock.Now = _clock.Now.AddHours(25);
            await Sut().QueueAsync(ToAll(), null);                       // a day later, allowed again
            Assert.Equal(2, Db.MarketingEmails.Count());
        }

        [Fact]
        public async Task SendTest_GoesOnlyToTheOwner_StraightAway_AndRecordsNothing()
        {
            await StoreAsync();
            await CustomerAsync("thandi@example.com", consent: true);

            await Sut().SendTestAsync(ToAll(), "owner@crumb.test");

            var test = Assert.Single(Email.Sent);
            Assert.Equal("owner@crumb.test", test.To);
            Assert.Equal("[Test] Winter sale", test.Subject);
            Assert.Contains("unsubscribe?token=test", test.TextBody);
            Assert.Empty(Db.MarketingEmails);
        }

        // --- Sending ---

        [Fact]
        public async Task Dispatch_SendsEachPersonTheirOwnCopy_WithTheirUnsubscribeLink_AndMarksThemSent()
        {
            await StoreAsync();
            var thandi = await CustomerAsync("thandi@example.com", consent: true);
            var lerato = await CustomerAsync("lerato@example.com", consent: true);
            await Sut().QueueAsync(ToAll(), null);

            var sent = await Dispatch().SendDueAsync(_store.Id, max: 10);

            Assert.Equal(2, sent);
            Assert.All(Recipients(), r => Assert.Equal(MarketingRecipientStatus.Sent, r.Status));
            foreach (var customer in new[] { thandi, lerato })
            {
                var copy = Email.Sent.Single(m => m.To == customer.Email);
                var token = $"{_store.Id:N}.{customer.Id:N}";
                Assert.Contains($"unsubscribe?token={token}", copy.TextBody);
                Assert.Equal($"<https://api.test/api/unsubscribe/one-click?token={token}>", copy.Headers!["List-Unsubscribe"]);
                Assert.Equal("List-Unsubscribe=One-Click", copy.Headers["List-Unsubscribe-Post"]);
            }
            Assert.Equal(2, (await Sut().GetAsync(Db.MarketingEmails.Single().Id))!.Sent);
        }

        [Fact]
        public async Task Dispatch_SendsAtMostTheBatchSize_AndOnlyWhatsDue()
        {
            await StoreAsync();
            for (var i = 0; i < 4; i++) await CustomerAsync($"c{i}@example.com", consent: true);
            await Sut().QueueAsync(ToAll(), null);

            Assert.Equal(3, await Dispatch().SendDueAsync(_store.Id, max: 3));
            Assert.Equal(1, await Dispatch().SendDueAsync(_store.Id, max: 3));
            Assert.Equal(0, await Dispatch().SendDueAsync(_store.Id, max: 3));
            Assert.Empty(await Dispatch().FindDueStoresAsync());
        }

        [Fact]
        public async Task Dispatch_SkipsSomeoneWhoWithdrewConsentAfterTheEmailWasSent()
        {
            await StoreAsync();
            var thandi = await CustomerAsync("thandi@example.com", consent: true);
            await CustomerAsync("lerato@example.com", consent: true);
            await Sut().QueueAsync(ToAll(), null);

            Assert.True(await Unsubscribe().UnsubscribeAsync($"{_store.Id:N}.{thandi.Id:N}"));
            await Dispatch().SendDueAsync(_store.Id, max: 10);

            Assert.Equal(["lerato@example.com"], Email.Sent.Select(m => m.To));
            Assert.Equal(MarketingRecipientStatus.Skipped, Recipients().Single(r => r.Email == "thandi@example.com").Status);
            var progress = (await Sut().ListAsync()).Single();
            Assert.Equal((1, 1, 0), (progress.Sent, progress.Skipped, progress.Waiting));
        }

        [Fact]
        public async Task Dispatch_AFailedSend_StopsTheRound_RetriesLater_AndGivesUpAfterFiveAttempts()
        {
            await StoreAsync();
            await CustomerAsync("a@example.com", consent: true);
            await CustomerAsync("b@example.com", consent: true);
            await Sut().QueueAsync(ToAll(), null);
            Email.Fail = true;

            Assert.Equal(0, await Dispatch().SendDueAsync(_store.Id, max: 10));
            var tried = Recipients().Single(r => r.Attempts == 1);
            Assert.Equal(MarketingRecipientStatus.Pending, tried.Status);
            Assert.Equal(_clock.GetUtcNow().UtcDateTime.AddMinutes(1), tried.NextAttemptAt);
            Assert.Equal(0, Recipients().Single(r => r.Id != tried.Id).Attempts); // the round stopped at the first failure

            // Not due again until its retry time; meanwhile the other one is tried (and fails).
            await Dispatch().SendDueAsync(_store.Id, max: 10);
            Assert.All(Recipients(), r => Assert.Equal(1, r.Attempts));

            for (var attempt = 2; attempt <= MarketingDispatchService.MaxAttempts; attempt++)
            {
                _clock.Now = _clock.Now.AddHours(2);
                await Dispatch().SendDueAsync(_store.Id, max: 10);
                await Dispatch().SendDueAsync(_store.Id, max: 10);
            }
            Assert.All(Recipients(), r => Assert.Equal(MarketingRecipientStatus.Failed, r.Status));
            Assert.Equal(2, (await Sut().ListAsync()).Single().Failed);

            // Failed copies stay failed.
            Email.Fail = false;
            _clock.Now = _clock.Now.AddHours(2);
            Assert.Equal(0, await Dispatch().SendDueAsync(_store.Id, max: 10));
        }

        [Fact]
        public async Task Dispatch_PutsBackACopyLeftMidSendByAStoppedWorker()
        {
            await StoreAsync();
            await CustomerAsync("a@example.com", consent: true);
            await Sut().QueueAsync(ToAll(), null);
            var stuck = Db.MarketingEmailRecipients.Single();
            stuck.Status = MarketingRecipientStatus.Sending;
            stuck.ClaimedAt = _clock.GetUtcNow().UtcDateTime;
            await Db.SaveChangesAsync();

            Assert.Equal(0, await Dispatch().SendDueAsync(_store.Id, max: 10)); // claimed just now: left alone

            _clock.Now = _clock.Now.Add(MarketingDispatchService.StuckAfter).AddMinutes(1);
            // (The real DbContext stamps StoreId on new rows; the in-memory test one doesn't, so only the count is checked.)
            Assert.Single(await Dispatch().FindDueStoresAsync());
            Assert.Equal(1, await Dispatch().SendDueAsync(_store.Id, max: 10));
            Assert.Equal(MarketingRecipientStatus.Sent, Recipients().Single().Status);
        }

        // --- Unsubscribing ---

        [Fact]
        public async Task Unsubscribe_WithdrawsConsent_IsFineTwice_AndDescribesWhoItIsFor()
        {
            await StoreAsync();
            var thandi = await CustomerAsync("thandi@example.com", consent: true);
            var token = $"{_store.Id:N}.{thandi.Id:N}";

            var before = await Unsubscribe().DescribeAsync(token);
            Assert.Equal(("Crumb & Co", "t*****@example.com", true), (before!.StoreName, before.MaskedEmail, before.Subscribed));

            Assert.True(await Unsubscribe().UnsubscribeAsync(token));
            Assert.True(await Unsubscribe().UnsubscribeAsync(token));
            var customer = Db.Customers.AsNoTracking().Single(c => c.Id == thandi.Id);
            Assert.Null(customer.MarketingConsentAt);
            Assert.NotNull(customer.MarketingConsentWithdrawnAt);
            Assert.False((await Unsubscribe().DescribeAsync(token))!.Subscribed);
        }

        [Fact]
        public async Task Unsubscribe_RefusesGarbage_UnknownCustomers_AndTokensForAnotherStore()
        {
            await StoreAsync();
            var thandi = await CustomerAsync("thandi@example.com", consent: true);

            Assert.False(await Unsubscribe().UnsubscribeAsync("not-a-token"));
            Assert.False(await Unsubscribe().UnsubscribeAsync(null));
            Assert.False(await Unsubscribe().UnsubscribeAsync($"{_store.Id:N}.{Guid.NewGuid():N}"));
            // The request is for this store (the storefront page sends X-Store); a token naming another store is refused.
            Assert.False(await Unsubscribe().UnsubscribeAsync($"{Guid.NewGuid():N}.{thandi.Id:N}"));
            Assert.Null(await Unsubscribe().DescribeAsync($"{Guid.NewGuid():N}.{thandi.Id:N}"));

            Assert.NotNull(Db.Customers.AsNoTracking().Single().MarketingConsentAt);
        }

        // --- What the email looks like ---

        [Fact]
        public async Task TheEmail_KeepsTheOwnersTextAsText_LinksAddresses_AndSaysWhoItsFromAndHowToStop()
        {
            await StoreAsync();
            await new StoreSettingsService(Db).UpdateContactAsync(StoreContactDetails.Empty with { Email = "hello@crumb.test" });
            var thandi = await CustomerAsync("thandi@example.com", consent: true);
            var drop = new Drop { Id = Guid.NewGuid(), StoreId = _store.Id, Name = "Summer Sessions" };
            Db.Drops.Add(drop);
            await Db.SaveChangesAsync();
            var from = await Messages().LoadSenderAsync();
            var content = new MarketingContent(
                "Doors at 8",
                "Hi <b>everyone</b>!\nBring ID.\n\nTickets: https://tickets.test/a?x=1&y=2.\n\n<script>alert(1)</script>",
                drop.Id,
                drop.Name);

            var message = Messages().ForCustomer(from, content, thandi.Id, thandi.Email);

            Assert.DoesNotContain("<script>", message.HtmlBody);
            Assert.DoesNotContain("<b>", message.HtmlBody);
            Assert.Contains("&lt;b&gt;everyone&lt;/b&gt;!<br>Bring ID.", message.HtmlBody);
            Assert.Contains("<a href=\"https://tickets.test/a?x=1&amp;y=2\"", message.HtmlBody);
            Assert.Contains("y=2</a>.", message.HtmlBody);                       // the full stop isn't part of the link
            Assert.Contains($"https://shop.test/s/marula-lane/drops/{drop.Id}", message.HtmlBody); // the drop button
            Assert.Contains("See Summer Sessions", message.TextBody);
            Assert.Contains("From Crumb &amp; Co, sent with Silvano Commerce", message.HtmlBody);
            Assert.Contains("Questions? Reply to this email or write to hello@crumb.test.", message.TextBody);
            Assert.Contains("Unsubscribe: https://shop.test/s/marula-lane/unsubscribe?token=", message.TextBody);
            // In HTML the long tokened address is behind the word, so it can't widen the email on a phone.
            Assert.Contains($"<a href=\"https://shop.test/s/marula-lane/unsubscribe?token={_store.Id:N}.{thandi.Id:N}\" style=\"color:#6b635a\">Unsubscribe</a>", message.HtmlBody);
            Assert.DoesNotContain($"Unsubscribe: https://", message.HtmlBody);
            Assert.Equal("hello@crumb.test", message.ReplyTo);
            Assert.Equal(["Hi <b>everyone</b>!\nBring ID.", "Tickets: https://tickets.test/a?x=1&y=2.", "<script>alert(1)</script>"],
                MarketingMessageFactory.Paragraphs(content.Body));
        }
    }
}
