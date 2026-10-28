# End-to-end tests (Playwright)

These exercise the real app against the real backend - no mocking. Before running:

1. Start Postgres: `docker compose up -d` (repo root).
2. Start the backend: `dotnet run` from `backend/SilvanoCommerce.Api`.
3. Run `npm run test:e2e` from `frontend/` - this auto-starts the Next.js dev server (`npm run dev`) if one isn't already running on `localhost:3000`.

The AI search spec hits the real `/api/ai/product-search` endpoint and only asserts on structure (a results view or the graceful-unavailable fallback), never on specific AI-generated wording - consistent with SRS section 26.

The admin spec logs in with the seeded dev-only admin credential (`admin@silvano.local` / `ChangeMe-Dev-123!`), already committed in `backend/SilvanoCommerce.Api/appsettings.Development.json` - not a real secret.
