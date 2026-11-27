# Testing

## Backend

From `backend/`:

```bash
dotnet test
```

Runs two projects:

- **`SilvanoCommerce.Application.Tests`** — unit tests (xUnit + EF Core InMemory), 96 tests
  covering product/category/variant/inventory/order business logic and every AI feature
  (search, recommendations, admin assistant, image upload) using fake `IAiProvider`/
  `IImageStorage` test doubles — no live external calls (AI or Blob Storage) in this suite.
- **`SilvanoCommerce.IntegrationTests`** — 8 tests via `WebApplicationFactory<Program>` against a
  real, throwaway `Testcontainers.PostgreSql` container (not the dev `docker-compose` database —
  no dependency on accumulated local data, and the same approach CI uses). Proves the real EF
  Core migrations apply cleanly against real Postgres, not just InMemory's looser semantics;
  covers product retrieval/search, order creation (confirms stock genuinely decrements), and AI
  tool execution (with `IAiProvider` swapped for a scripted fake — still no live Anthropic calls).
  Payments: `PayFastGatewayTests` check PayFast signing and ITN verification against signatures
  computed independently. `PaymentFlowTests` run connect → order → signed ITN (posted with no
  `X-Store`, as PayFast does) → paid → emails, plus cancel and expiry releasing stock, owner-only
  settings and encrypted credentials. Only PayFast's `/eng/query/validate` call is faked.
  Several gateways (ADR-020): `YocoGatewayTests` check Yoco's webhook signatures against one computed independently
  in Node (Standard Webhooks: HMAC-SHA256 over id, timestamp and body), tampered/old/live-mode webhooks refused,
  checkouts in cents with the order id as idempotency key, and live keys refused before Yoco is called.
  `YocoPaymentFlowTests` fake Yoco at the HTTP level: the owner connects Yoco next to PayFast (a webhook is registered),
  the shopper chooses Yoco, a signed webhook with no `X-Store` marks the order paid with emails, forged or underpaid
  webhooks change nothing, Yoco being down gives `503` with the stock back, owner-only access, and disconnecting deletes
  the webhook. `PaymentConnectionsMigrationTests` migrate a fresh database from before the change with an old PayFast
  row and check it still decrypts afterwards (and after migrating back down).
  Storefront videos: `StoreVideoTests` cover video management and reorder over HTTP, who may change videos and the
  homepage layout, store isolation (another store gets `404`s and never sees them), and the layout's `text[]` column.
  Marketing emails: `MarketingEmailTests` send through the real worker into a capturing sender: owner only, test
  copies, a drop's consenting buyers only, one-click unsubscribe from the `List-Unsubscribe` header with no `X-Store`,
  a queued copy skipped after unsubscribing, two rounds at once still sending each copy once, and store isolation.
  `EmailDeliveryTests` checks Reply-To and the unsubscribe headers really go out over SMTP (Mailpit).
  Stock races: `StockConcurrencyTests` fire requests at the same moment against real Postgres: 10 orders for the last
  unit (one succeeds, nine get `409`), 20 orders for 10 units (exactly 10 succeed: a clash with another sale is
  retried, not reported as sold out), an order losing one of its items takes no stock at all, reopening two cancelled
  orders for one unit reopens one, an order released four times at once gives its stock back once, and the database
  refuses negative stock. Removing the `xmin` concurrency check makes the first four fail (they oversell).
  Delivery details: `DeliveryDetailsTests` place a delivery order and read its address and note back from Postgres,
  check only the owner changes collection/delivery settings, and that a way the store switched off is refused.
  Fulfilment: `FulfilmentTrackingTests` ship an order as staff (customers 403, anonymous 401), receive the "on its way"
  email through the real outbox worker, open its status page with the real Data Protection key (no sign-in, no street),
  and check the key opens nothing at another store or once edited; a customer's own orders carry working keys.
  Phone and channel: `PhoneAndChannelTests` refuse an order without a phone or with a bad one, read the normalised phone
  and the channel back from Postgres, check the per-channel sales summary is staff-only, and that the customers list
  keeps the latest number.
  Listing assistant: `ProductDraftTests` fake the AI and post a real multipart photo: staff only (customer 403,
  anonymous 401), the photo reaches the provider byte for byte, the store's category grounds the draft, an unproven
  claim is removed, nothing is saved, and the per-user limit gives `429`.

Requires Docker running (for the Testcontainers-backed integration tests) — no other local setup.

## Frontend

From `frontend/`:

```bash
npm run lint
npx tsc --noEmit
npm run test:e2e
```

`test:e2e` runs the Playwright suite in [`frontend/e2e/`](../frontend/e2e/README.md) — real
browser-driven journeys against the real backend, no mocking. See that README for the exact
preconditions (Postgres + backend running) and what each spec covers; in short: product
browsing, cart behaviour, AI search (asserts only on structure — a results view or the graceful
fallback — never exact AI-generated wording), admin functionality (login → real product list),
and onboarding (store signup → verification email → owner signed in → staff invite accepted in a
second browser → owner password reset), and customer accounts (guest checkout → create an account
with that email via the emailed link → the guest order is in the account → checkout prefilled), and payments (a fresh store is refused PayFast's shared test merchant, connects its own sandbox account → checkout
posts a signed form to PayFast, stubbed → cancelling releases the order), and storefront videos (a fresh store
adds, edits, reorders, hides and deletes YouTube videos, an invalid link is refused, and the "Events & media" layout
shows them click-to-play through `youtube-nocookie.com`, stubbed), and stock selling out (an item sells out while it's
in a shopper's cart: checkout says it "just sold out" and the cart is kept), and delivery (an address and note reach
the confirmation, the email and the admin order; the owner switches delivery off and checkout offers only collection),
and fulfilment (the owner ships with tracking, the shopper's email links to a status page that updates when delivered),
and phone and channel (a WhatsApp share link becomes a WhatsApp order with the shopper's number and a chat link). Every
checkout in the specs fills in a phone, since it's required. The listing assistant spec drafts from notes against the
real AI (structure only, like AI search, and the "unavailable" message counts as a pass) and checks the plain form
still saves a product. The onboarding,
customer-account and payments specs read the real emails from the
docker-compose Mailpit inbox (`MAILPIT_URL`, default `http://localhost:8025`).

## What's deliberately not automated, and why

- **No live AI provider calls anywhere in either automated suite.** Every AI-feature test (search,
  recommendations, admin assistant) uses a fake provider test double. This is a deliberate
  reading of SRS §26 ("AI Testing"): tests check structure, validity, grounding, and business
  constraints, not exact model output — which a live, non-deterministic call couldn't assert on
  reliably anyway, and would make the suite slow, flaky, and cost money on every run.
- **No image-upload e2e spec.** Driving a real file input through a live Azurite container adds
  CI orchestration beyond what this slice needed; verified manually and via backend unit tests
  (`ProductImageServiceTests`) instead — a reasonable gap to revisit if upload behavior becomes a
  real regression risk.
- **No automated payment against PayFast itself.** The suites fake PayFast's validate call and stub its
  payment page, so they never depend on PayFast's sandbox. A form signed by the API was checked by hand against
  the real sandbox (accepted; the same form with the amount changed was rejected). The ITN round trip needs a
  public API address, so it's checked on staging. The same goes for Yoco: connecting a real test key and its webhook
  round trip need Yoco itself and a public HTTPS URL, so the Playwright spec only checks that a live key is refused;
  the full flow is in the integration tests, and the real round trip is checked on staging.
- **No Playwright run in CI** (`.github/workflows/ci.yml` runs `dotnet test` + frontend
  lint/typecheck on every PR, not the e2e suite) — orchestrating Postgres + backend + frontend
  together inside a GitHub-hosted runner is a bigger lift than this project has needed yet; e2e is
  run locally before merging anything that touches a user-facing flow.
