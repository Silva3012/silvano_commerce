# ADR-018: Marketing Email Sending

**Status:** Accepted

## Context

Stores record which customers agreed to news and offers (an unticked box at checkout, POPIA opt-in), and drops list
who bought from them. The next step is letting the owner email those people: all subscribers, or a drop's buyers.

What existed didn't fit sending to many people at once:
- **Account emails** (verification, invites, resets) are sent inline during the request.
- **Order emails** go through an in-memory queue (`ChannelEmailOutbox`, ADR-012), which loses mail on restart. That's
  acceptable for a receipt, but not for a campaign to 200 people.
- **Sending limits:** every store sends from the platform's Azure-managed domain (`DoNotReply@…azurecomm.net`).
  Azure gives managed domains its lowest sending limits and rejects sends over them. Higher limits need a verified
  custom domain and a support request, and new senders are expected to ramp up over weeks.
- **Replicas:** the API can run as 2 replicas, so two background workers may run at once.

POPIA section 69 requires every direct-marketing message to identify the sender and give the recipient a way to opt
out. Mail providers also expect bulk mail to offer one-click unsubscribe (RFC 8058).

## Decision

**1. A durable send queue in Postgres.**
- `MarketingEmail` holds what the owner wrote (subject, plain-text body, audience, drop) and when.
- `MarketingEmailRecipient` holds one row per person, with a status: `Pending`, `Sending`, `Sent`, `Skipped` or
  `Failed`.
- The audience is resolved **when the owner sends**: customers who agree to marketing at that moment, and, for a drop,
  only those with a completed order.
- A restart loses nothing: whatever is `Pending` is picked up again.

**2. A paced background worker.**
- `MarketingEmailWorker` (Api) runs every `Marketing:TickSeconds` (default 30). For each store with copies due, it
  sends up to `Marketing:SendsPerTick` (default 5). That's about 10 emails a minute per store, within the
  managed domain's limits.
- Each store is handled in its own scope with that store set as the current one, like the abandoned-signup cleanup.

**3. Claim before sending, so two replicas never send the same copy.**
- A worker claims a recipient by changing `Pending` to `Sending`. `Status` is a concurrency token, so the second
  replica's save fails and it skips that recipient.
- A copy left in `Sending` for over 10 minutes (its worker stopped mid-send) goes back to `Pending`. If that worker
  had in fact sent it before stopping, the person gets it twice. That's rare, and better than never sending.

**4. Consent is checked again just before each copy.** Someone who unsubscribes after the owner pressed send, but
before their turn, is `Skipped`.

**5. Failures back off, then give up.**
- A failed send is retried after 1, 5, 15, then 60 minutes; the fifth failure marks it `Failed`.
- A round stops at its first failure, since that is usually a rate limit the rest would hit too.

**6. Every copy carries its reader's own unsubscribe.**
- The token is sealed with ASP.NET Core Data Protection (purpose `SilvanoCommerce.Unsubscribe.v1`). It holds the
  store and customer ids, can't be read or edited, and doesn't expire, since old emails' links should keep working.
  The keys already live in the database for payment credentials (ADR-016), so every replica can read them.
- **The link in the email** opens a storefront page with a confirm button, so mail scanners that open links don't
  unsubscribe anyone.
- **`List-Unsubscribe` and `List-Unsubscribe-Post` headers** point at `POST /api/unsubscribe/one-click`, which mail
  apps call directly. That path is exempt from `X-Store`, and the token names the store.
- A request made for one store (the storefront page sends `X-Store`) never accepts another store's token.

**7. What the email says.**
- The owner writes plain text, never HTML. It's encoded, and only then are web addresses made clickable, so nothing
  typed becomes markup.
- A drop email gets a button to the drop's page.
- **Footer:** who it's from ("From {store}, sent with Silvano Commerce"), why the reader got it, the store's contact
  email if set (also the Reply-To address, since the platform sender is no-reply), and the unsubscribe link.

**8. Guard rails.**
- Owner only, like the marketing list download.
- A per-store limit of `Marketing:MaxRecipientsPerStorePerDay` (default 200) people in any 24 hours. Every store
  shares the platform's sending reputation, so one store's mistake mustn't burn it for all of them.
- A test copy to the owner before sending, which records nothing.

## Consequences

- Sending is gradual: an email to 200 people takes about 20 minutes at the default pace. The admin shows progress
  (sent, waiting, skipped, failed).
- **Before real volume:** the platform needs a verified custom sending domain (SPF, DKIM, DMARC) and an Azure quota
  increase. Then raise `SendsPerTick` and the daily limit (`infra/README.md`, "Marketing email").
- Not built: open or click tracking, bounce and complaint handling (ACS delivery reports aren't wired up),
  scheduling, and double opt-in. A guest could still tick consent for someone else's address; every email's
  unsubscribe link is the remedy.
- Order and account emails are unchanged.

## Alternatives considered

- **The existing in-memory outbox.** It loses queued mail on restart and has no per-recipient state, so there would be
  no progress, no retry and no protection against double sends.
- **A message broker or a hosted email marketing service (Mailchimp, SendGrid Marketing).** A broker adds
  infrastructure the modular monolith doesn't need for this volume. A hosted service would mean copying customer
  data to a third party and handling its consent and unsubscribe sync, which is heavier for the beta than sending
  through the provider we already use.
- **Row locking (`SELECT … FOR UPDATE SKIP LOCKED`).** It's the classic Postgres queue claim, but needs raw SQL in the
  Application layer. An optimistic concurrency token gives the same once-only guarantee through EF Core.
- **Unsubscribe tokens in the database (like one-time tokens).** That would need a row per customer per email. A sealed
  token needs no storage and works for every email the customer ever got.
