# ADR-011: Multi-Tenancy with a Shared Database and Store-Scoped Rows

**Status:** Accepted

## Context

Silvano Commerce started as one store: every table implicitly belonged to it, and the only user
was an admin created at startup. Onboarding store owners through self-service signup means many
independent stores on one deployment, each seeing only its own catalogue, orders, customers,
staff and settings. The PRD lists multi-tenancy as a future capability; this is where it lands.

The risk with multi-tenancy is a single forgotten `WHERE` clause leaking one store's data into
another. With roughly 40 queries across eight services, plus three AI features that read data
through the same services, relying on every query remembering to filter wasn't acceptable.

## Decision

**One database, a `StoreId` column on every business row.** A `Store` entity (`Slug`, `Name`,
`Status`) owns `Category`, `Product`, `ProductVariant`, `Inventory`, `Customer`, `Order`,
`OrderItem`, `User` and `StoreSettings`, all marked with an `IStoreOwned` interface. Uniqueness
that used to be global is now per store: SKU, customer email, admin email, and the settings row.

**Isolation is enforced in one place, the `DbContext`, not in each query:**

- An EF Core **global query filter** on every `IStoreOwned` entity limits reads to the current
  store. With no store set, the filter compares against an empty id and matches nothing, so it
  fails closed.
- A **`SaveChanges` guard** stamps new rows with the current store and refuses to save any row
  that belongs to a different store, or any store-owned row when no store is set.
- The current store lives in a scoped `ITenantContext`. It can be set once per request; switching
  to a different store mid-request throws.

**The API learns the store from the request.** Store-scoped endpoints require an `X-Store: {slug}`
header. `TenantResolutionMiddleware` resolves it to an active store (unknown or inactive → `404`)
and checks that a signed-in caller's token carries the same `store_id` claim (mismatch → `403`).
So a valid token for store A can never act on store B. Platform-level routes (`/api/stores`) run
without a store.

**The frontend puts the store in the path:** `/s/{slug}/...` for both storefront and admin. The
admin cookie is scoped to `/s/{slug}`, so the browser only sends a store's session on that store's
pages, and each store has its own cart in `localStorage`.

The `AddStores` migration backfills every existing row into one default store (`silvano`), so the
original store keeps working unchanged, just at its new URL.

## Consequences

- Existing services needed no query changes. The AI search, recommendation and admin-assistant
  tools are store-scoped for free because they call the same services.
- Proven on real Postgres: `TenantIsolationTests` set up a second store, which reuses a SKU and
  the admin email the default store already has, and check that neither store can list, read,
  update or deactivate the other's data. They also cover a cross-store token getting `403`, new
  rows being stamped, and the AI tools seeing only the current store. Switching off the query
  filter makes 10 of the 17 integration tests fail.
- Code that runs outside a request (startup seeding, admin bootstrap) must set the store
  explicitly. `Program.cs` does this for the default store.
- One noisy store shares the database with all the others. That's acceptable for a POC with a
  handful of stores, and the same trade-off as ADR-009.
- Tokens issued before this change have no `store_id` claim, so existing admins must sign in again.

## Alternatives considered

- **Database (or schema) per store:** stronger isolation, but every signup would mean provisioning
  and migrating a new database. That's far more infrastructure than a POC needs.
- **Filtering by hand in every query:** no framework magic, but a single omission leaks data, and
  nothing proves the omission isn't there.
- **Subdomains (`crumb-and-co.example.com`):** nicer URLs, but they need wildcard DNS and TLS
  certificates that staging's default Azure address doesn't have. The path-based slug can move to
  subdomains later without changing anything below the frontend.
