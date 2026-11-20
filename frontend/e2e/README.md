# End-to-end tests (Playwright)

These exercise the real app against the real backend - no mocking. Before running:

1. Start Postgres: `docker compose up -d` (repo root).
2. Start the backend: `dotnet run` from `backend/SilvanoCommerce.Api`.
3. Run `npm run test:e2e` from `frontend/` - this auto-starts the Next.js dev server (`npm run dev`) if one isn't already running on `localhost:3000`.

The AI search spec hits the real `/api/ai/product-search` endpoint and only asserts on structure (a results view or the graceful-unavailable fallback), never on specific AI-generated wording - consistent with SRS section 26.

The admin spec logs in with the seeded dev-only admin credential (`admin@silvano.local` / `ChangeMe-Dev-123!`), already committed in `backend/SilvanoCommerce.Api/appsettings.Development.json` - not a real secret.

The customer-account spec checks out as a guest on the demo store with a fresh email, creates an account with it through the emailed link, and checks the order appears in the account. Like the onboarding spec, it reads emails from Mailpit (shared helper: `e2e/helpers/mailpit.ts`).

The onboarding spec signs up a brand-new store each run (a unique address like `e2e-shop-<timestamp>`), follows the verification, staff-invite and password-reset links from the real emails, and needs **Mailpit** running: it's part of `docker compose up`, and the spec reads it at `http://localhost:8025` (override with `MAILPIT_URL`). Each run leaves its test store behind in the local database; that's harmless locally.

The payments spec signs up its own store (so the shared `silvano` store keeps taking test orders), adds one product through the API (`API_URL`, default `http://localhost:5172`), checks PayFast's shared test merchant is refused, connects a made-up sandbox account in Admin → Payments, and checks out. PayFast's page is stubbed with `page.route`, so the spec doesn't depend on the sandbox being up: it checks the signed form posted to PayFast (merchant, amount, signature, notify and cancel URLs), then follows the cancel link back and checks the order was released. The ITN round trip is covered by the backend's `PaymentFlowTests`, and against real PayFast on staging.

The storefront-videos spec signs up its own store (so layout changes never touch the stores other specs use), adds a ticket and a T-shirt through the API, manages YouTube videos in Admin → Videos and applies the "Events & media" homepage layout. YouTube is stubbed with `page.route`, so the spec checks what the storefront asks YouTube for (thumbnail, then the `youtube-nocookie.com` player only after pressing play), not that YouTube is up.
