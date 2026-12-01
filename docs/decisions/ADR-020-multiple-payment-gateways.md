# ADR-020: Several payment gateways per store, one adapter each

**Status:** Accepted (beta: test mode only)
**Builds on:** [ADR-016](./ADR-016-store-payment-gateways.md)

## Context

ADR-016 let each store connect its own PayFast sandbox account: one gateway per store, one adapter, and checkout
always a signed form post. South African merchants use many gateways (PayFast, Yoco, Peach Payments, Stitch, Ozow…),
and the platform's aim is to make selling easy for them, so a store has to be able to use the gateway it already has,
or several at once, with the shopper choosing at checkout.

We also considered the platform collecting every store's money through one account of its own and paying stores out
(the Takealot model). That makes Silvano Commerce a Third Party Payment Provider (PASA registration through a
sponsoring bank, FICA on every store, liability for refunds, chargebacks and fraud). Store platforms such as Shopify and
WooCommerce instead have each merchant connect their own gateway, and that is what Silvano Commerce is: store software,
not a marketplace. A gateway's own split-payments ("sub-merchant") product, where the gateway holds the money, could be
added later as one more option.

## Decision

- **One adapter per gateway** behind `IPaymentGateway` (Application). Each adapter declares its `CredentialFields`
  (the admin form builds itself from them), connects (checks and tests the owner's values, registering a webhook when
  the gateway needs one), disconnects, creates a checkout, identifies which order a notification is about, and
  verifies it. `PaymentGatewayRegistry` finds adapters by provider name. Policy stays in `PaymentService`: the order,
  its store, the amount check, idempotency, "paid after cancelling", emails.
- **Several connections per store**: `StorePaymentConnection` (one per store and provider) replaces
  `StorePaymentSettings`. Non-secret `Settings` and secret `Secrets` are JSON objects of strings (jsonb), each secret
  encrypted on its own with Data Protection as before. The migration copies PayFast rows across in plain SQL, keeping
  the already-encrypted values, so connected stores keep working without decrypting anything.
- **Checkout styles**: a `PaymentCheckout` is either `post` (submit signed fields, PayFast) or `redirect` (go to a page
  the API already created server-side, Yoco). The gateway's checkout id is kept on `Order.PaymentCheckoutId`.
- **Shopper's choice**: `GET /api/payments/methods` lists the store's gateways; `CreateOrderRequest.PaymentProvider`
  chooses one (left out: the first, so older callers keep working; not connected: `400`, before any stock is taken).
- **Notifications** arrive raw (body and headers) at `POST /api/payment-notifications/{provider}`. The order is found by
  our order id (PayFast) or the gateway's checkout id (Yoco), and only among orders placed through that same gateway, so
  one gateway's notification can never pay another's order.
- **If a gateway can't start a payment**, the order is cancelled at once (stock back) and the shopper gets a `503` with
  "try again", instead of stock being held until the unpaid-order job.
- **Yoco** (second adapter): the owner enters a test secret key; connecting registers a webhook at Yoco for
  `/api/payment-notifications/yoco` (which also tests the key) and keeps its `whsec_` secret encrypted. Checkouts are
  created with `POST /api/checkouts` (amount in cents, ZAR, `Idempotency-Key` = order id, our success/cancel pages).
  Webhooks are verified the Standard Webhooks way: HMAC-SHA256 over `{webhook-id}.{webhook-timestamp}.{raw body}` with
  the base64 secret after `whsec_`, any `v1,` signature may match, the timestamp within 3 minutes. Only
  `payment.succeeded` with the order's amount pays an order. A Yoco webhook receives every payment on the merchant's
  account, so events for checkouts that aren't ours are ignored.
- **Beta: test mode only.** PayFast stays on its sandbox host; Yoco refuses `sk_live_` keys and live-mode events.

## Consequences

- Adding a gateway is one adapter class and its registration in `Program.cs`, plus an optional "get your keys" guide
  on the admin page. No schema change.
- Each gateway's integration is our code to maintain, including changes to its API; aggregators (Peach Payments,
  Stitch) could cover many payment methods through one adapter and are worth evaluating per tester demand.
- Yoco's webhook needs a public HTTPS URL, so its full round trip can only be exercised on staging (or through a
  tunnel). Locally it's covered by integration tests with Yoco faked at the HTTP level.
- The Yoco webhook payload fields used (`type`, `payload.amount`, `payload.id`, `payload.mode`,
  `payload.metadata.checkoutId`) follow Yoco's documented events and a working open-source integration; they should be
  confirmed against a real test payment on staging before testers rely on Yoco.
- Down-migrating keeps PayFast connections only (the old table has one gateway per store).

## Alternatives considered

- **Platform-held money (marketplace model):** rejected for the reasons above.
- **One generic "credentials" blob encrypted as a whole:** simpler code, but the migration would have had to decrypt
  and re-encrypt PayFast's values; encrypting each secret on its own keeps the migration pure SQL.
- **Separate notification URLs per store** (e.g. with a connection id): not needed, because the order is found from the
  notification itself and verified with that store's secret.
