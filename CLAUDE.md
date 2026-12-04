# Silvano Commerce — Agent Development Guide

This file guides AI agents (Claude Code and others) working anywhere in this repo. For product/architecture background see [README.md](README.md), [docs/PRD.md](docs/PRD.md), and [docs/SRS.md](docs/SRS.md). Layer-specific conventions live in [backend/CLAUDE.md](backend/CLAUDE.md) and [frontend/CLAUDE.md](frontend/CLAUDE.md) — read those too when working in either directory.

## Core Principle

> The database is the source of truth. The backend enforces business rules. AI provides interpretation, recommendations, and natural-language interaction — it does not own business data.

AI must never invent products, prices, or inventory quantities; never access PostgreSQL directly; never bypass application business rules. All AI-driven actions go through controlled application capabilities (read-only tools for the POC — see Slice 11).

Architecture is a modular monolith (`Api → Application → Domain`, `Infrastructure` implementing Application's abstractions) — see the README's diagrams for the full picture. Do not introduce microservices, generic repositories, CQRS, MediatR, event sourcing, message brokers, vector databases, or RAG unless the project develops an actual demonstrated requirement for them. Prefer the simplest design that correctly supports the current slice.

Keep the system business-agnostic: prefer `Product` / `ProductVariant` / `Category` over `HairProduct` / `HairLength` / `HairTexture`. Hair-specific data should live in product attributes/variants, not in type names or schema.

## Development Method — Vertical Slices

Do not build "all entities → all services → all controllers → all frontend → AI at the end." Build one business capability end-to-end at a time:

```
Domain → Persistence → Application → API → Frontend → Testing
```

A slice is not complete just because its backend compiles. The amount of work in each layer depends on the slice, but it should progress toward all of them.

## Slice Roadmap

1. **Category + Product** — catalogue entities, `GET/POST /api/products`, product listing/detail frontend. *(Status: see below — done end-to-end including tests.)*
2. **Product Variants + Inventory** — `ProductVariant` (SKU, length, colour, texture, price, IsActive) and `Inventory` (ProductVariantId, Quantity, UpdatedAt); frontend variant selection with price/stock display. No stock-reservation/concurrency handling yet unless a flow requires it.
3. **Customer Product Browsing** — real storefront pages (`/`, `/products`, `/products/[id]`) using live API data, no hard-coded catalogue data.
4. **Cart** — client-side cart (variant, name, selected variation, unit price, quantity, subtotal). Frontend pricing is never authoritative — backend recalculates at order time.
5. **Orders** — `Customer` / `Order` / `OrderItem`; backend validates products/variants/quantities, computes authoritative totals, never trusts frontend-supplied totals. Simple status lifecycle (Pending/Confirmed/Completed/Cancelled). Payment integration is out of scope for the POC.
6. **Admin Authentication** — backend-enforced authorization (not just frontend route guards), no plaintext passwords, POC-appropriate auth (don't over-engineer identity infra).
7. **Admin Product Management** — CRUD/deactivate for categories and products at `/admin`, `/admin/products`; backend remains the validation authority.
8. **Admin Inventory + Orders** — `/admin/inventory`, `/admin/orders`; low-stock visibility, order status updates. Foundation for the AI admin assistant.
9. **AI Natural-Language Product Search** — LLM interprets free text into structured, validated search criteria; the *application* performs the actual search against PostgreSQL. AI interprets, it never invents results.
10. **AI Product Recommendations** — grounded in real catalogue attributes/inventory. No vector DB/embeddings/recommendation engine unless demonstrably needed.
11. **AI Admin Assistant** — natural-language Q&A over commerce data via controlled, read-only tools (`get_products`, `get_low_stock_products`, `get_orders`, `get_sales_summary`, etc.). No unrestricted DB access, no destructive actions.
12. **Testing + Error Handling** — meaningful tests across product/inventory/order logic, AI structured-output validation and tool execution, key API↔Postgres integration paths, and important frontend user journeys. AI tests should check behavior/constraints, not exact wording.
13. **Docker + CI/CD + Deployment** — consistent local run via Docker (Next.js → ASP.NET Core → PostgreSQL, AI provider external); eventual push → build → test → docker build → deploy pipeline. Secrets via env vars, never committed.
14. **Documentation + Portfolio** — README, architecture diagram, PRD, SRS, ADRs, API docs, setup/testing docs, screenshots, AI architecture notes. The repo should read as a software-engineering POC, not just a website.

## Beta Roadmap (current)

Goal: put the platform in front of **potential retailers as beta testers on staging** (`develop`), gather
feedback, and let that feedback decide the next roadmap. No retailer is signed yet and **no real money moves**
in the beta. Payments were scoped in later (B7) as **PayFast sandbox only**. Live payments, delivery and
production stay out of scope until testers have used it.
Production (`main`) stays unpromoted. Same working method as the slices: one item at a time, its own
`feat/*` branch and PR, verified before moving on.

1. ✅ **B1 Cost + abuse protection** (done, branch `feat/beta-cost-abuse-protection`, see ADR-015 and the state
   entry at the end of this file; the Anthropic console spend limit has been set by the user) — rate-limit the public AI endpoints (`POST /api/ai/product-search`,
   `POST /api/ai/recommendations`, both currently unthrottled) and the admin assistant; set a monthly spend
   limit in the Anthropic console (manual, outside the code). **Must resolve first:** the storefront calls the
   API from the Next.js server (Server Components and Server Actions), and nothing forwards the shopper's IP,
   so the API sees the frontend container's IP for everyone. Per-IP limits therefore act as one shared bucket —
   this already applies to the existing `email-sending` limit (5 per 15 min in staging), which could block
   testers signing up at the same time. Decide how to identify the caller (forward the client IP from the
   frontend and trust it only from the frontend, or partition per store/user) before adding new limits.
   Consider caching recommendations per product, since they run on every product page view.
2. ✅ **B2 Demo store** (done: PR #33 merged; Marula Lane is live on staging at `/s/marula-lane`, loaded with
   `scripts/demo-store/seed.mjs` — see the state entry at the end of this file) — one polished sample store on staging with realistic products, variants, stock, photos
   and store settings, so testers see a store that looks real before building their own.
3. ✅ **B3 Order emails** (done, branch `feat/beta-order-emails`; see the state entry at the end of this file) — order confirmation to the shopper and a new-order alert to the store owner, using the
   existing `IEmailSender`/`EmailLayout`. Email must never block or fail order placement.
4. ✅ **B4 Beta labelling** (done, branch `feat/beta-labelling`; see the state entry at the end of this file) — a visible beta banner on the platform and every store, and clear checkout copy that
   orders are test orders and no payment is taken.
5. ✅ **B5 Feedback** (done in code, branch `feat/beta-feedback`; the Google Form itself is the user's to create, then
   `gh variable set FEEDBACK_URL` — see the state entry at the end of this file) — an in-app feedback link (an external form is fine — no new backend needed) and a short
   tester guide: what to try (sign up a store, add products, place a test order, try AI search, the admin
   assistant) and what to report.
6. ✅ **B6 Monitoring** (done, branch `feat/beta-monitoring`; see the state entry at the end of this file) — API health check endpoint wired to Container Apps probes, and error alerts from Log
   Analytics, so problems surface before testers report them.
7. ✅ **B7 Payments, PayFast sandbox** (done in code, branch `feat/beta-payments`; ADR-016 and the state entry at the
   end of this file) — scoped in at the user's request: each store connects its own PayFast sandbox account (or
   PayFast's public test merchant, since removed: see the follow-up entry at the end of this file), shoppers pay on
   PayFast's page, and stores without a gateway keep test orders. The ITN round trip was verified on staging on
   2026-11-20 with the user's own sandbox account (order 7ee4b42a turned Paid, "Paid (sandbox)" in admin, emails sent).

### Pre-tester gaps (current; B8 is on hold until these are closed)

Product gaps to close before testers see the platform. Same method: one item at a time, its own `feat/*` branch
off `develop`, Domain → Persistence → Application → API → Frontend → Tests, verified before moving on.

- ✅ **G1 Stock concurrency** (done, branch `feat/stock-concurrency`; ADR-019 and the state entry at the end of this file) — two simultaneous orders must never oversell. Inventory currently has no concurrency
  token (`OneTimeToken.UsedAt` is the only one in the codebase). Options: Postgres `xmin` as a concurrency token on
  `Inventory`, or a conditional `UPDATE ... WHERE Quantity >= n`. The losing order gets a clear 409 ("just sold
  out"), stock never goes negative, and the same protection applies to un-cancelling an order
  (`OrderService.UpdateOrderStatusAsync`). Proven by an integration test that fires concurrent orders at real
  Postgres for the last unit.
- ✅ **G2 Delivery details** (done, branch `feat/delivery-details`; see the state entry at the end of this file) (no fees, no courier logic — owners arrange and pay for their own delivery and packaging) —
  at checkout the shopper chooses Collect or Deliver to me. Deliver requires an address (simple SA address fields);
  both allow an optional note (e.g. a preferred Pudo locker). Stored on the order, shown in admin order detail,
  order emails and the owner alert. Checkout copy makes clear the store will arrange delivery. `Order.TotalAmount`
  is unchanged (no delivery fee), so PayFast's amount check is unaffected. A store setting lets the owner turn off
  "Deliver to me" or "Collect" if they don't offer it.
- ✅ **G3 Fulfilment status** (done, branch `feat/fulfilment-status`; see the state entry at the end of this file) — a separate `FulfilmentStatus` (Unfulfilled, ReadyForCollection, Shipped, Delivered),
  kept separate from `OrderStatus` the same way `PaymentStatus` is. Optional tracking number/link, a "shipped" /
  "ready for collection" email via the existing outbox, and a shopper-facing order status page.
- ✅ **G4 Phone + channel** (done, branch `feat/phone-and-channel`; see the state entry at the end of this file; the phone was made **required**, at the user's request) — optional `Customer.Phone` (normalised to E.164, SA default +27; email stays required),
  `Order.Channel` (Web, WhatsApp, Instagram, TikTok, Other) taken from a `?ch=` tag on shared links, kept in the
  cart and sent at checkout. Admin "Share on WhatsApp" / copy-link buttons on product and drop pages. Channel shown
  on orders and in the sales summary.
- ✅ **G5 AI listing assistant** (done, branch `feat/ai-listing-assistant`; see the state entry at the end of this file) (AI-004), text notes **and** photo from the start — `POST /api/ai/product-draft`
  (StoreAdmin, own `AiEndpoint` rate limit per user), multipart: notes and/or one image (jpeg/png/webp, resized to
  ~1000px on the long side before sending, size-capped). On `/admin/products/new` the owner gets a draft (name,
  description, category, variants with attributes) that fills the form; nothing is saved until the owner saves
  through the existing endpoints, after which the frontend uploads the same photo through the existing product
  image endpoint (the draft request never stores the image). `IAiProvider` needs an image-capable
  structured-output method; Anthropic SDK types stay inside Infrastructure. Grounding: pass the store's real
  categories and its existing colour/texture/size values; a suggested `categoryId` must exist or it becomes a
  "suggest new category" hint; flag near-duplicate categories; price only if it appears in the notes (checked in
  code), never stock; SKUs generated by code. From a photo the AI may describe only what is visible or stated in
  the notes — never origin, material, "100% human hair" or similar claims a photo cannot prove. Tests use the fake
  provider and check these rules (made-up category id dropped, price not in notes removed, image passed through).

Later, not now: delivery fees/options, Pudo API adapter, returns workflow.

8. **B8 Invite testers** (unblocked: G1–G5 are all done in code) — send the staging link with the guide, collect feedback, then write the next roadmap
   from it (expected candidates: live payments and a second gateway (the feedback form asks which), stock
   reservation/concurrency, delivery, order lifecycle, legal pages, production bootstrap).

## Development Rules for Agents

1. **Continue from the existing repository.** Inspect current structure, existing implementations, PRD/SRS, and any ADRs before changing code. Don't recreate existing work or assume a file exists without checking.
2. **Work incrementally.** One meaningful step at a time; build/test/verify after significant changes before continuing.
3. **Preserve architectural boundaries.** Thin controllers, business logic in Application, entities in Domain, EF Core/DB concerns and AI-provider-specific code in Infrastructure.
4. **Don't over-engineer** (see Core Principle above for the specific list of things to avoid introducing prematurely).
5. **Don't invent requirements.** If unclear: check PRD → SRS → existing architecture → existing decisions → if still unclear, surface the ambiguity instead of silently deciding.
6. **Stay business-agnostic** in naming and schema.
7. **AI is never the source of truth** — Database → Backend → Business rules → AI interaction, never AI → invented business data.
8. **Complete vertical slices** — don't call a slice done when only its persistence layer exists.

## Current Project State

**Slice 1 (Category + Product) is complete end-to-end, including its loose ends:**
- Domain: `Category`, `Product` entities ✅
- Persistence: `SilvanoCommerceDbContext`, `ProductConfiguration`, PostgreSQL config, EF Core migration, dev seeding ✅
- Application: `ProductDto`/`CategoryDto`, `IAppDbContext`, `ProductService` (`GetAllProductsAsync`, `GetProductByIdAsync`, `CreateProductAsync`, `UpdateProductAsync`, `DeactivateProductAsync`), `CategoryService` (`GetAllCategoriesAsync`, `CreateCategoryAsync`, `UpdateCategoryAsync`, `DeactivateCategoryAsync`) ✅
- API: `GET/POST/PUT/DELETE /api/products`, `GET/POST/PUT/DELETE /api/categories` (per `docs/SRS.md` §9.1–9.2; `DELETE` = deactivate/soft-delete, matching the PRD's "deactivate products" admin action — no hard deletes) ✅
- Frontend: product listing page (`/products`) and product detail page (`/products/[id]`) consuming the real API, listing links through to detail ✅
- Testing: `SilvanoCommerce.Application.Tests` — 17 passing tests across `ProductServiceTests` and `CategoryServiceTests` (CRUD, validation, not-found paths) ✅

Note: mutation endpoints were unauthenticated from Slice 1 through Slice 5, by design — the SRS says "administrative mutations require authentication," but auth was explicitly Slice 6. As of Slice 6, `POST`/`PUT`/`DELETE` on both `/api/products` and `/api/categories` carry `[Authorize(Policy = "Admin")]`; confirmed live (401 without a token, success with one).

**Slice 2 (Product Variants + Inventory) is complete end-to-end:**
- Domain: `ProductVariant` (ProductId, Sku, Length, Colour, Texture, Price, IsActive), `Inventory` (ProductVariantId, Quantity, UpdatedAt); `Product.Variants` nav collection ✅
- Persistence: `ProductVariantConfiguration` (unique `Sku` index, per SRS §23 "unique product SKUs"), `InventoryConfiguration` (unique `ProductVariantId` index enforcing the 1:1), EF Core migration `AddProductVariantsAndInventory`, dev seeding (multiple variants per product, including one zero-stock and one low-stock variant for demo purposes) ✅
- Application: `ProductVariantDto`, `ProductDetailDto`; `ProductService.GetProductByIdAsync` now returns `ProductDetailDto` with nested active variants + resolved stock quantity ✅
- API: variant/stock data is nested inside `GET /api/products/{id}` rather than exposed via separate `/api/variants`/`/api/inventory` endpoints — `docs/SRS.md` §9 defines no such endpoints, and the PRD structures "Product Variations" as a Product *Details* concern, not a catalogue-listing one, so `GET /api/products` (the list) is unchanged ✅
- Frontend: product detail page renders a client-side `VariantSelector` (`features/products/VariantSelector.tsx`) showing per-variant price and stock state (in stock / low stock / out of stock) ✅
- Testing: 2 new `ProductServiceTests` covering active-variant filtering + stock resolution (including the no-inventory-row fallback to 0) — 19 tests total, all passing ✅

Scope notes: no admin CRUD for variants/inventory yet (that's Slice 7/8); catalogue is still the original 5 seeded products, not yet expanded to the 10–20 the SRS targets for richer demo data (§24) — that's a seed-data task, not an entity/API gap, and can be picked up whenever.

**Slice 3 (Customer Product Browsing) is complete, scope expanded beyond the literal roadmap text (approved):**
- The only literal gap — `/` still being `create-next-app` boilerplate — is closed: it's now a real server-rendered storefront page with nav, a short intro, and a "Featured products" grid (first 4 active products via the existing `getProducts()`), linking to `/products`.
- Scope was expanded to also cover the PRD's "Product Catalogue" requirements (browse by category, filter, view availability), because SRS §11.1 ("Traditional Search") defines `GET /api/products?category=&colour=&texture=&minLength=&maxLength=` as the exact mechanism Slice 9 (AI search) will call into later — building it now means Slice 9 won't need to revisit it.
- Application: `ProductFilter` record; `ProductService.GetAllProductsAsync` takes an optional filter — category is SQL-translatable, colour/texture/length-range are applied client-side after materializing (EF/Npgsql can't translate the free-text `Length` string parsing to SQL; noted as a scaling caveat in code, fine at this POC's catalogue size). `ProductDto` gained `IsAvailable` (an EF-translatable `EXISTS` subquery — any active variant with stock > 0), satisfying the PRD's "view availability" bullet without pulling full variant data into the list payload ✅
- API: `GET /api/products` now accepts `category`, `colour`, `texture`, `minLength`, `maxLength` query params, matching the SRS's literal contract exactly ✅
- Frontend: new `components/layout/Header.tsx` (first use of the `components/` folder the SRS's §20 structure already documented but nothing had created yet) rendered site-wide from `app/layout.tsx`; new `features/products/ProductCard.tsx` shared by homepage and listing; new `features/categories/api.ts` (frontend's first consumer of the Slice-1 `GET /api/categories` endpoint); `/products` is a server component reading `searchParams`, with a plain `<form method="get">` category dropdown — no client JS needed, consistent with the rest of the app being server components ✅
- Testing: 6 new `ProductServiceTests` (category/colour/length-range filters, a combined-filter same-variant-must-match-all case, and `IsAvailable` true/false) — 25 tests total, all passing ✅

Scope notes: colour/texture/minLength/maxLength are backend-supported per the SRS contract but have no dedicated frontend UI control yet (only category does) — deliberate, not an oversight; free-text name search ("Search products" in the PRD) is left to Slice 9's AI search, since no plain-text-search endpoint is specified anywhere in the SRS.

**Slice 4 (Cart) is complete — client-side only, no backend entity/API, per SRS §22 ("may be maintained client-side" for the POC):**
- `types/cart.ts`: `CartItem { productId, productVariantId, productName, selectedVariation, unitPrice, quantity }` — matches SRS §22's field list; `Subtotal` is computed (`unitPrice * quantity`) wherever displayed rather than stored, to avoid a redundant field that could drift ✅
- `features/cart/CartContext.tsx`: `CartProvider`/`useCart()` (React Context), persisted to `localStorage` (`silvano-cart`), loaded/saved only inside `useEffect` (never during SSR) with a try/catch for private-browsing/storage-disabled cases. `addItem` merges into an existing line by `productVariantId` (increments quantity) instead of duplicating rows. Wrapped around `{children}` + `<Header />` in `app/layout.tsx` ✅
- `features/products/VariantSelector.tsx` gained an "Add to cart" button (disabled when the selected variant's stock is 0 — reuses data already shown, not a new rule); adds happen at quantity 1, adjusted afterward in the cart ✅
- New `features/cart/CartBadge.tsx` (item-count pill) in `components/layout/Header.tsx`'s new "Cart" nav link — keeps Header itself a server component, isolates the live-state read to one small client island ✅
- New `/cart` page (`app/cart/page.tsx`, fully client-rendered — cart data is 100% local state, no server-fetch benefit unlike `/products`): line items with quantity input, computed subtotal, remove button, grand total, empty-cart state linking back to `/products` ✅

Scope notes: no backend order/price/inventory recalculation yet — SRS §22 explicitly defers that to "before production payment processing is introduced," i.e. Slice 5 (Orders). No quantity-vs-stock cap on the cart's quantity input either; real stock validation happens at order time per spec, not here.

Verification note: no browser/computer-use tool was available this session, so interactivity couldn't be click-tested directly. What *was* verified in-session: `tsc`/`next build` clean, every page SSRs to 200 with no hydration-unsafe `localStorage` access (the `useEffect`-only guard), and the button/empty-state markup renders correctly server-side. The user has since manually confirmed Add to Cart → header badge updating works. Quantity editing, removal, and reload-persistence on `/cart` itself haven't been explicitly confirmed either way yet — worth a quick manual check, though the same `CartContext` code path backs all of it.

**Slice 5 (Orders) is complete — scoped to order *placement* only (approved):**
- `GET/PUT /api/orders*` (SRS §9.4's read/status-update endpoints) are deliberately **not** built here — the PRD lists viewing/managing orders as an Administrator capability, and the roadmap puts `/admin/orders` + order-status updates under Slice 8. Building them now would mean guessing at admin-listing/transition rules Slice 8 actually owns. This slice only needed `OrderStatus` to exist (defaulting `Pending`), not to be transitionable yet.
- Domain: `Customer` (Id, Name, Email, CreatedAt), `Order` (Id, CustomerId, Status, TotalAmount, CreatedAt, UpdatedAt), `OrderItem` (Id, OrderId, ProductVariantId, Quantity, UnitPrice, Subtotal — stored, not computed like the cart's, since a placed order's subtotal is a frozen historical fact), `OrderStatus` enum (`Pending, Confirmed, Completed, Cancelled`) ✅
- Persistence: unique index on `Customer.Email` (backs find-or-create), `Order.Status` stored as a string via `HasConversion<string>()`, migration `AddOrders`. Seeder adds 3 sample orders (approved) as plain entity inserts — deliberately does **not** decrement the Inventory quantities Slice 2/3 seeded specifically to demo zero/low/ample stock states ✅
- Application: `OrderService.CreateOrderAsync` — `CreateOrderRequest`/`CreateOrderItemRequest` carry only `ProductVariantId`/`Quantity`, no price field anywhere, so "never trust frontend-supplied totals" is enforced by the type shape, not just convention. Validates each variant exists/is active/has sufficient stock (rejects with the specific failing variant named), finds-or-creates the `Customer` by case-insensitive email match (approved), snapshots `UnitPrice` from the variant's current price, decrements `Inventory.Quantity`, and saves everything in one `SaveChangesAsync` (atomic — confirmed live that a rejected multi-reason order leaves stock untouched, not partially decremented) ✅
- API: `POST /api/orders` only, `ValidationException` → 400 (same convention as `ProductService`) ✅
- Frontend: `/cart` gained an inline checkout form (no new route — SRS's page list has none) collecting guest name/email, calling the new `features/orders/api.ts`; on success clears the cart (new `CartContext.clearCart()`) and shows an order confirmation panel; on failure shows the backend's actual rejection message inline (required widening `apiFetch` in `lib/api-client.ts` to surface response body text, not just the status code) and leaves the cart untouched ✅
- Testing: 6 new `OrderServiceTests` (totals + inventory decrement, nonexistent/inactive variant, insufficient stock, customer reuse vs. new-customer-by-email) — 31 tests total, all passing ✅

Verified live end-to-end via curl against the real seeded data: placed a real order and confirmed `unitPrice`/`subtotal`/`totalAmount` matched the variant's actual price (the request has no price field to fake), confirmed stock dropped by exactly the ordered amount, confirmed insufficient-stock/nonexistent-variant/empty-cart all reject with 400 and leave stock untouched, and confirmed two orders with differently-cased versions of the same email resolved to one `Customer` row. Same browser-click-testing caveat as Slice 4 applies to the checkout *form* itself (name/email submission → confirmation panel) — the underlying API it calls has been directly verified, but the form's own click path hasn't been.

**Post-implementation fix**: the user's own manual browser test of the checkout form hit a CORS error (`No 'Access-Control-Allow-Origin' header`). The backend had no CORS policy at all — this had been invisible until now because every prior browser-facing page (`/`, `/products`, `/products/[id]`) fetches server-side in Next.js (SSR, no CORS involved); checkout is the first call made directly from client-side JS in the browser. Fixed in `Program.cs` with a configurable `AddCors`/`UseCors` policy reading allowed origins from `Cors:AllowedOrigins` (set to `http://localhost:3000` in `appsettings.Development.json`). Re-verified via a real preflight `OPTIONS` + POST with `Origin: http://localhost:3000` — both now return `Access-Control-Allow-Origin`. If this moves beyond local dev (Slice 13, Docker/deployment), the allowed-origins config will need a production value too.

**Slice 6 (Admin Authentication) is complete and fully verified**, including a code review (PR #7) — authored on a different session with no .NET SDK available, so it had never been built/run before this; now it has.
- Mechanism: ASP.NET Core JWT bearer. `POST /api/auth/login` → `{accessToken, expiresAt, email, role}`; `GET /api/auth/me` (Admin policy) lets the frontend verify a token. Login failure is a uniform 401 (no unknown-email vs wrong-password distinction) ✅
- Domain: `User` (Id, Email, PasswordHash, Role, CreatedAt) + `UserRole { Admin }` per SRS §7.6. Persistence: `UserConfiguration` (unique Email, Role as string), migration `AddAdminUsers` — hand-written (no `dotnet ef` when authored); verified via `dotnet ef migrations has-pending-model-changes` to exactly match the current model, and applied cleanly to the real dev DB ✅
- Application/Auth: `AuthService`, `IPasswordHasher` + `Pbkdf2PasswordHasher` (BCL PBKDF2-SHA256, 210k iterations, versioned `v1.iter.salt.hash` format, constant-time compare), `ITokenGenerator`/`JwtTokenGenerator`/`JwtOptions`. `Microsoft.AspNetCore.Authentication.JwtBearer 10.0.12` restores and builds cleanly ✅
- Authorization: `"Admin"` policy on POST/PUT/DELETE of `/api/products` and `/api/categories`; GETs and `POST /api/orders` stay public — all confirmed live (401 without a token, 201 with one, DELETE still blocked, public endpoints still public) ✅
- Dev admin seeded via `DbSeeder.SeedAdminAsync` (separate from `SeedAsync`, so already-seeded DBs still get one) — confirmed live, including login with the seeded credentials ✅
- Frontend: httpOnly cookie (`silvano-admin-token`) set by `features/auth/actions.ts`; `proxy.ts` does an optimistic cookie-presence redirect for `/admin/*`; `requireAdmin()` in `features/auth/session.ts` is the real backend-checked gate. Full flow (visit `/admin` unauthenticated → redirected to `/admin/login` → sign in → land on `/admin` signed in → sign out) manually verified by the user in a real browser ✅
- Testing: `AuthServiceTests` (valid login, case-insensitive email, wrong password, unknown email, hash not plaintext, salted, malformed hash) — 41 tests total (backend-wide), all passing ✅

Known, deliberately deferred findings from the PR #7 review (not blocking, tracked here so they aren't lost):
1. The admin user is only ever seeded inside `IsDevelopment()` (`Program.cs`) — no bootstrap path exists to create the first admin outside dev. Fine for a local POC; revisit before Slice 13 (Docker/deployment) actually ships anywhere.
2. `Pbkdf2PasswordHasher.Verify()` (`Application/Auth/Pbkdf2PasswordHasher.cs`) calls `.Split('.')` on the hash with no null check — a null `PasswordHash` throws `NullReferenceException` instead of returning `false`. Low risk today (nothing constructs a `User` without one), cheap one-line fix whenever it's picked up.

**Slice 7 (Admin Product Management) is complete — scope expanded beyond the literal roadmap text (approved):**
- Scope was expanded to also cover `ProductVariant` CRUD (create/edit/deactivate variants, set variant prices), per the PRD's fuller admin list and Slice 2's own forward note that variant CRUD belonged to "Slice 7/8." Inventory (stock quantities) stays Slice 8's. Product images are explicitly skipped — no field, no storage mechanism specified anywhere in the SRS, a genuine unspecified infrastructure decision rather than a UI gap, left for an explicit future call. No "reactivate" capability either — the PRD only ever says "deactivate."
- **Necessary precondition fixed first**: `GET /api/products` and `GET /api/categories` always filtered to active-only, so an admin screen could never see what it just deactivated. Both gained an `includeInactive` query param (`ProductFilter.IncludeInactive`, a new `CategoryService.GetAllCategoriesAsync(includeInactive, ...)` overload) — honored only when `User.IsInRole("Admin")` in the controller, so public/unauthenticated callers always get active-only regardless of what's in the query string (confirmed live: deactivated a product, confirmed the public endpoint dropped to 4, confirmed `includeInactive=true` without a token stayed at 4, confirmed it returned 5 with an admin token). `GetProductByIdAsync` got the same fix for its nested variant list (`includeInactiveVariants` param) — caught mid-implementation, since the product edit page needs to show a variant it just deactivated too.
- New `ProductVariant` CRUD: `CreateVariantRequest`/`UpdateVariantRequest`, `ProductVariantService` (validates product exists, SKU uniqueness with a friendly `ValidationException` ahead of the DB's unique index, creates the variant **and** its required zero-stock `Inventory` row — actually stocking it is Slice 8's job), new `ProductVariantsController` nested under the product (`/api/products/{productId}/variants`, no SRS endpoint existed to match since none is specified there) — all `[Authorize(Policy = "Admin")]`. Confirmed live: 401 without a token, create/update/duplicate-SKU-rejection/deactivate all behave correctly, and a new variant shows up in the public detail response with `stockQuantity: 0` ✅
- Frontend: new `features/admin/` folder (the one SRS §20 feature directory nothing had used until now) — `products-api.ts`/`categories-api.ts` (admin-only, always token-bearing, kept separate from the public `features/products|categories/api.ts`), `actions.ts` (Server Actions mirroring `features/auth/actions.ts`'s state-object pattern, each calling the new `requireAdminToken()` helper first). Pages: `/admin/products` (list, including inactive), `/admin/products/new`, `/admin/products/[id]/edit` (product fields + inline variant management — one page, not a separate route, matching how the PRD groups these), `/admin/categories` (list + inline create + deactivate, no edit UI — kept to the approved plan's "simpler, no sub-entity" scope even though the backend PUT exists). `/admin` landing gained nav links ✅
- **Incidental fix caught along the way**: `apiFetch` (`lib/api-client.ts`) called `.json()` unconditionally, which would throw on any `204 No Content` response — never surfaced before because the frontend had never actually called a `DELETE` endpoint until this slice's deactivate buttons. Now returns early on 204.
- Testing: 9 new backend tests (`ProductVariantServiceTests` — create/zero-stock-inventory, duplicate SKU, product-not-found, update preserving stock, deactivate, not-found paths; plus `includeInactive`/`includeInactiveVariants` cases on `ProductServiceTests`/`CategoryServiceTests`) — 51 tests total, all passing ✅

Verification note: no browser tool was available this session, so the admin forms' click-through was verified by the user directly instead — confirmed working. Combined with the in-session verification (every backend endpoint via curl, `tsc`/`next build` clean, all admin routes correctly redirecting unauthenticated visitors), this slice is fully confirmed end-to-end.

**Slice 8 (Admin Inventory + Orders) is complete**, finishing two pieces deliberately deferred earlier — `GET/PUT /api/orders*` (Slice 5 built only `POST`) and inventory quantity management (Slice 2/7 both left "actually stocking it" for here):
- Two real ambiguities resolved with the user up front: cancelling an order restores the stock it had reserved, and the reverse (un-cancelling) re-decrements it, rejecting if stock is no longer sufficient in the meantime; the stock-update endpoint sets an absolute quantity, not a delta.
- `OrderService` gained `GetAllOrdersAsync` (newest first), `GetOrderByIdAsync`, `UpdateOrderStatusAsync` (parses the status string via `Enum.TryParse`, keeping the DTO's existing string-based `Status` convention rather than introducing enum JSON binding). The cancel/un-cancel stock logic is symmetric and idempotent — same-status updates touch no stock, confirmed live with a full cancel→un-cancel round-trip (58→59→58) and a rejected un-cancel when stock had sold out in between (confirmed nothing changed) ✅
- New `Application/Inventories/` (deliberately plural — a straight `Inventory` namespace collided with the existing `Domain.Entities.Inventory` class, caught at first build): `InventoryDto` (flat, one row per variant — joins `ProductVariant`+`Product`+`Inventory`, avoids the admin page needing N product-detail calls), `InventoryService.GetAllInventoryAsync` (ordered low-to-high, `lowStockOnly` filters to ≤5 — the same threshold `VariantSelector`'s `stockLabel()` already uses client-side, not a new arbitrary number), `UpdateStockAsync` (sets the absolute quantity). SRS §6.2 names `InventoryService` as its own Application-layer service and §15 has Slice 11's future `get_low_stock_products`/`get_inventory` AI tools calling straight into it — this slice's method shapes were chosen with that reuse in mind ✅
- API: `OrdersController` gained `GET`/`GET {id}`/`PUT {id}/status`; new `InventoryController` (`GET /api/inventory?lowStockOnly=`, `PUT /api/inventory/{productVariantId}`) — both entirely `[Authorize(Policy = "Admin")]`, confirmed live (401 without a token) ✅
- Frontend: `/admin/orders` (list), `/admin/orders/[id]` (items + a status-change form — the four `OrderStatus` values in a `<select>`), `/admin/inventory` (flat table, inline per-row quantity update, low-stock rows flagged). New `features/admin/orders-api.ts`/`inventory-api.ts` following the established admin-token pattern; `actions.ts` gained `updateOrderStatusAction`/`updateStockAction`. `/admin` landing gained both nav links ✅
- Testing: 15 new backend tests (`InventoryServiceTests` — ordering, low-stock filter, active-only, update, not-found; `OrderServiceTests` additions — list/get-by-id, status update, cancel restores stock, un-cancel re-decrements, un-cancel rejects on insufficient stock, same-status no-op, invalid status, order not found) — 66 tests total, all passing ✅

Verified live end-to-end via curl against the real seeded/accumulated dev data: the full cancel→un-cancel stock round-trip, the insufficient-stock rejection on un-cancel (with the correct variant named in the message), invalid-status rejection, `lowStockOnly` filtering correctly, and a `PUT /api/inventory` change immediately reflected in the public `GET /api/products/{id}` stock figure. All three new admin routes correctly redirect unauthenticated visitors via the existing `proxy.ts` matcher. Same as every admin form before it: the actual click-through (status dropdown, inventory quantity fields) hasn't been manually tested yet — no browser tool was available this session.

**Slice 9 (AI Natural-Language Product Search) is complete** — the first real external AI integration, confirmed with the user: Anthropic Claude via the official `Anthropic` NuGet package, structured-output mode (`OutputConfig.Format`/`JsonOutputFormat`), not "please output JSON" prompting or a hand-rolled HTTP client.
- **The key architectural move**: no new product-query logic was written at all. `AiSearchService` only turns free text into the existing `ProductFilter` (Slice 3) and hands off to the existing `ProductService.GetAllProductsAsync(filter, ...)` — the exact same method traditional search already uses. This satisfies SRS §13's "the LLM should not perform the actual product query" and PRD AI-001's "AI must never invent products, prices, stock quantities" *by construction*: the LLM's output never touches the database, it only ever becomes query parameters for code that already existed and was already tested.
- `ProductFilter`/`ProductService`/`GET /api/products` gained `MaxPrice` (SQL-translatable `BasePrice <= MaxPrice`) — PRD AI-001's own example criteria includes it, but traditional search's documented query string never did; now both share it, not an AI-only fork.
- New `Application/Ai/`: `IAiProvider` (one method for now - `GenerateStructuredOutputAsync`; SRS §12's three-method example is explicitly illustrative, the other two wait for Slice 10/11 to actually need them), `AiSearchCriteria`/`AiSearchCriteriaDto`, `Prompts/ProductSearchPrompt.cs` (SRS §17: role/task/expected-output/data-constraints/fallback-behaviour, explicit instruction to return all-null rather than invent an unreferenced attribute), `AiSearchService` (deserializes the provider's JSON, applies SRS §18's "application validation" pass - non-negative bounds, `MinLength <= MaxLength` - separately from the provider's own schema-level validation, maps to `ProductFilter`), `AiSearchUnavailableException` (one exception for every failure mode - provider error, malformed JSON, failed validation - uniformly mapped to a 503, never leaking the raw error to the client) ✅
- New `Infrastructure/Ai/`: `AiOptions`, `AnthropicAiProvider` - logs the real exception server-side (`ILogger`, added after an actual live failure proved the generic catch-and-wrap was swallowing useful diagnostics with no server-side trace at all) while still returning only the safe generic message to callers ✅
- New `AiController` (`POST /api/ai/product-search`, public - same posture as `GET /api/products`, this is a storefront feature) ✅
- **Config**: `Ai:Provider`/`Ai:Model`/`Ai:ApiKey` live in the root `.env`/`.env.example`, *not* `appsettings.Development.json` - unlike the JWT secret or dev admin password (synthetic, local-only values already committed there), an AI API key is a real billable external credential, same category as the Postgres connection string's existing `.env`-only treatment. If the key is empty/unset, every AI search request cleanly 503s at call time (not a startup crash) while the rest of the app keeps working - confirmed live.
- Frontend: homepage gained a plain GET search form (PRD's "Homepage... AI shopping/search functionality" bullet) submitting to a new `/search` page (Server Component, not in the SRS's page list but an obvious UI structure for "search," not an invented business requirement) - shows "Searching for: ..." built from the returned interpreted criteria for transparency, reuses the existing `ProductCard`, and falls back to a plain "AI search is temporarily unavailable" message + link to `/products` on any backend failure ✅
- Testing: 7 new `AiSearchServiceTests` using a fake `IAiProvider` test double (no live API calls in the suite - costly, non-deterministic, and SRS §26 itself says to test structure/validity/grounding/business-constraints, not exact LLM text): valid criteria → correct real DB-backed products (proves the LLM's output never reaches the DB directly), empty criteria → all active products, `maxPrice` filtering, provider failure/malformed JSON/negative length/min>max all → `AiSearchUnavailableException` — 73 tests total, all passing ✅

Verified live end-to-end with a real Anthropic account: the full request/auth/schema-constraint pipeline is proven correct — a direct call reached the Messages API successfully and returned a clean, well-formed API error (`"Your credit balance is too low..."`), not a code-level failure of any kind. Confirmed the account has no spendable credits yet, which the graceful-failure path handled exactly as designed end-to-end: backend 503 with a safe message (full exception logged server-side only), frontend's `/search` page rendering the correct fallback UI, and `GET /api/products` completely unaffected throughout.

**Post-implementation fix**: after the user topped up Anthropic credits, AI search was still 503'ing with nothing logged server-side. Root cause: nothing in the repo ever loaded the root `.env` file into real OS environment variables — `Ai:ApiKey`/`Ai:Provider`/`Ai:Model` only reach `IConfiguration` via `AddEnvironmentVariables()`, which reads whatever's actually in the process environment, not `.env`'s file contents. Whenever the backend was started from a plain shell/terminal (as opposed to whatever had `.env` exported into it during the original Slice 9 test), `Ai:ApiKey` came back empty, and `AnthropicAiProvider` short-circuits to `"AI provider is not configured."` *before* the network call or the `catch` block that logs — hence the silent 503. Fixed by adding the `DotNetEnv` NuGet package to `SilvanoCommerce.Api` and calling `Env.TraversePath().Load()` at the very top of `Program.cs`, before `WebApplication.CreateBuilder(args)`, gated to skip in `Production` (a real deployment injects env vars directly and has no `.env` file to find). Confirmed live: a fresh `dotnet run` from a plain shell with zero manually-exported env vars now correctly picks up `.env`, and `POST /api/ai/product-search` returns a real `200` with Claude's actual interpreted criteria (`colour: "black", texture: "straight", minLength: 16, maxLength: 20, maxPrice: 1500`) for the PRD's own worked example query. **The AI search happy path is now fully proven end-to-end** — the only remaining gap is the already-documented zero-results issue below, not availability.

**Known, deliberately deferred finding (not fixed, tracked here so it isn't lost)**: that same live call returned `200` with an empty `products` array — correct interpretation, zero matches. Diagnosed as two *pre-existing*, Slice 9-independent issues: (1) Slice 2's seed data never populated `Texture`/`Colour` on the "Straight Bundle" variants despite the product's own name/description saying "straight texture" — only `Length` was set; (2) Slice 3's filter logic does case-insensitive **exact** matching on colour/texture (not substring/contains), so "black" never matches a seeded `"Natural Black"`. Neither was touched here — both are real design decisions affecting already-shipped, already-tested behaviour — pending the user's call on whether to fix the seed data, the filter semantics, both, or neither.

**Slice 10 (AI Product Recommendations) is complete** — per SRS §14's flow diagram (`Product Details → Recommendation API → Candidate Products → AI Recommendation Service → Recommended Products → Frontend`), the application generates real candidate products first; the AI only ever ranks/selects among those.
- **Zero `Infrastructure/Ai` changes needed** — `IAiProvider`/`AnthropicAiProvider` were already fully generic from Slice 9 (one method, any system prompt/schema), proving out the abstraction's reuse value.
- `ProductService` gained `GetCandidateProductsAsync(excludeProductId, ct)` — all other **active** products with their active variants, same projection shape `GetProductByIdAsync` already uses. New `Application/Ai/Prompts/RecommendationPrompt.cs` (role/task/data-constraints per SRS §17), new `AiRecommendationService.RecommendAsync(productId, ct)`: fetches the source product (`KeyNotFoundException` if missing) and candidates (skips the AI call entirely and returns `[]` if there are none — no point spending a request on nothing to recommend from), sends both to the AI as JSON (id/name/category/price/variant colour-texture-length), and **validates every returned ID against the real candidate set** before returning anything — filtering out/deduping/capping at 3, preserving the AI's order. This validation step, not the JSON schema, is what actually enforces SRS §26's "recommendations only reference existing products." New `AiRecommendationUnavailableException` (kept separate from Slice 9's `AiSearchUnavailableException` rather than sharing/renaming, to avoid touching already-merged Slice 9 code for a cosmetic reuse) ✅
- Catalogue is still only 5 seeded products (Slice 2's long-noted scope gap) — candidates are deliberately **not** scoped to the same category (most categories currently have exactly one product), so the AI itself judges similarity from real attribute data across the whole catalogue rather than a pre-narrowed, often-empty pool ✅
- API: `AiController` (from Slice 9) gained `POST /api/ai/recommendations` (`{ "productId": "<guid>" }`), same POST-with-body convention as `product-search` for consistency within the same controller — public, same posture as `GET /api/products`. 404 if the product doesn't exist, 503 (safe generic message) on any AI failure ✅
- **Live bug caught immediately via Slice 9's own logging addition**: the first real call 503'd; the server-side log (thanks to the `ILogger` warning added during Slice 9's own debugging) showed `AnthropicBadRequestException: "output_config.format.schema: For 'array' type, property 'maxItems' is not supported"` — Anthropic's structured-output schema validator rejects `maxItems` on array types. Fixed by dropping it from the JSON schema (moved the "at most 3" instruction into the schema's `description` instead) since the cap was already enforced in code (`.Take(3)`) regardless, not dependent on the schema constraint ✅
- Frontend: new `features/ai-recommendations/api.ts` (`getRecommendations(productId)`, reuses the existing `Product` type — no new type needed since the response is a plain product list), new `features/products/RecommendedProducts.tsx` (async Server Component, renders nothing on an empty list or any fetch error so recommendations can never break the product page), rendered on `app/products/[id]/page.tsx` below `VariantSelector` ✅
- Testing: 7 new `AiRecommendationServiceTests` (valid output → real products in AI's order, a fabricated ID filtered out, more than 3 valid IDs capped at 3, empty candidate pool → `[]` with the provider never invoked, provider failure/malformed JSON → `AiRecommendationUnavailableException`, nonexistent source product → `KeyNotFoundException`) — 80 tests total, all passing ✅

Verified live end-to-end against the real seeded data: `POST /api/ai/recommendations` for the Body Wave Bundle (PRD's own worked example) correctly returned the Straight Bundle and Deep Wave Closure — never the source product, never a fabricated ID; a nonexistent `productId` returned 404; the product detail page's SSR output genuinely includes a working "You may also like" section with real, correctly-linked products.

**Slice 11 (AI Admin Assistant) is complete** — per PRD AI-003 / SRS §15-17, §26-27, ADR-004: administrators ask natural-language questions about business data, answered via **controlled, read-only application tools** (`get_products`, `get_product`, `get_low_stock_products`, `get_inventory`, `get_orders`, `get_order`, `get_sales_summary`) - never direct DB access, no destructive/transactional tools (SRS §16's explicit POC guidance).
- **Architectural choice: a hand-written tool-calling loop, not the C# SDK's `BetaToolRunner`** — the runner is still beta, and Slice 9 already hit one real SDK-shape drift from trusting cached docs over the compiler. A manual loop keeps the exact same `client.Messages.Create` call already proven in `AnthropicAiProvider`, and makes SRS §16's trust rule ("if that tool does not exist, it cannot be executed") a literal, auditable dictionary lookup rather than something to verify against a runner's internals ✅
- `IAiProvider` gained a second method, `RunToolConversationAsync(systemPrompt, userMessage, List<AiToolDefinition> tools, executeToolAsync callback, ct)` — no Anthropic SDK types leak into `Application`; tool schemas are passed as plain JSON strings, same style as the existing `GenerateStructuredOutputAsync`. `AnthropicAiProvider` owns all SDK mechanics (building `Tool`s, the request/tool_use/tool_result loop, bounded at 5 iterations → `AiAdminAssistantUnavailableException` if exceeded); `AiAdminAssistantService` owns all the *policy* — the 7 tools and what each one actually calls — supplied as one dispatch dictionary built from already-existing `ProductService`/`InventoryService`/`OrderService` methods. Only names in that dictionary ever execute; everything else gets a `{"error": "Tool 'X' is not available."}` result handed back to the model, never a thrown exception ✅
- **Real bug caught by the test suite, not live testing this time**: the first version of the "not available" guard ran the lookup *after* dispatch, so an unregistered tool name still ended up recorded in the transparency `ToolCalls` list even though nothing executed. `AskAsync_UnregisteredToolName_NeverExecutesAndReturnsErrorResult` caught it; fixed by checking the allowlist before dispatch, not after ✅
- New `OrderService.GetSalesSummaryAsync()` → `SalesSummaryDto(TotalOrders, TotalRevenue, OrdersByStatus)` — `TotalRevenue` sums every non-`Cancelled` order's `TotalAmount`, a reasonable default, not an SRS-specified formula ✅
- API: `AiController` gained `POST /api/ai/admin-assistant` (`{ "question": "<string>" }`), the one AI endpoint that's genuinely `[Authorize(Policy = "Admin")]` — the others (product-search, recommendations) are public customer-facing features; this one matches PRD's "Administrators can ask..." framing and SRS §20's `/admin/ai` route ✅
- Tool calls are logged by name at Information level (SRS §27 — "AI tool calls" is one of the events to log) ✅
- Frontend: new `/admin/ai` page (same `requireAdminToken()` gate as every other `/admin/*` page), `AdminAssistantForm.tsx` (`"use client"`, `useActionState`, exact shape of the existing `OrderStatusForm.tsx` — the one difference being it doesn't `redirect()` on success, since the point is showing the answer on the same page), new `features/admin/ai-api.ts` / `askAdminAssistantAction`. Answer is shown with a "Used: get_x, get_y" transparency line, same spirit as Slice 9 surfacing its interpreted search criteria ✅
- Testing: 5 new `AiAdminAssistantServiceTests` using a scripted fake `IAiProvider` that drives the real `executeToolAsync` callback itself (not just returning canned text) — `get_low_stock_products` round-trips real inventory data, an unregistered tool name never executes anything, `get_product`/`get_order` with a bad/missing id return an error string without throwing, provider failure → `AiAdminAssistantUnavailableException` — 85 tests total, all passing ✅

Verified live end-to-end with a real Anthropic account and the real seeded/accumulated dev data: asked "Which products are low in stock?" → called `get_low_stock_products`, answered accurately from the real (empty, at the time) result rather than inventing a number; asked for a full sales summary → called `get_sales_summary`, reported the real order count/revenue/status breakdown; asked it to "delete all products that are out of stock" → it correctly refused (no such tool exists), fell back to the real `get_inventory` tool to answer the stock question anyway, and never attempted anything destructive. Confirmed 401 without a token, and confirmed `/admin/ai` redirects unauthenticated visitors exactly like every other `/admin/*` page. Tool calls visible in `Admin assistant called tool '...'` log lines. Same browser-click-testing caveat as every prior admin form: the actual click-through of the question textbox/submit button hasn't been manually tested in a browser this session.

**Slice 12 (Testing + Error Handling) is complete** — per SRS §25-26: unit, integration ("API → database"), and frontend ("critical user interactions") testing, plus sweeping up one real deferred error-handling gap.

**Audit finding, not new work**: Slices 1-11 already satisfied essentially all of §25's "Unit Tests" list and *every item* of §26's AI-testing checklist (structure, validity, grounding, tool usage, business constraints) via the 89 existing `Application.Tests`. The two genuine gaps were (1) nothing ever ran against a real Postgres - every test used EF InMemory - and (2) zero frontend test tooling existed at all.

- **Error handling**: `Pbkdf2PasswordHasher.Verify()` (deferred from the Slice 6 PR review) threw `NullReferenceException` on a null `PasswordHash` instead of returning `false`. Fixed (`IPasswordHasher.Verify` now takes `string?`), with 4 new `Pbkdf2PasswordHasherTests` ✅
- **Backend integration tests** — new `SilvanoCommerce.IntegrationTests` project using `WebApplicationFactory<Program>` (required adding `public partial class Program;` after `app.Run()` - the standard, zero-behavior-change idiom for top-level-statement `Program.cs` files) against a **throwaway `Testcontainers.PostgreSql` container**, not the dev docker-compose database - no dependency on this machine's accumulated dev data, no manual `docker compose up` precondition, same approach Slice 13's eventual CI will need anyway. Migrated via `Database.MigrateAsync()` before the host starts (the first real proof the EF Core migrations apply cleanly against real Postgres, not just InMemory's looser semantics); the app's own `IsDevelopment()` seeding (`DbSeeder.SeedAsync`/`SeedAdminAsync`) then runs automatically on host startup, same as real dev - no parallel seeding logic. One `PostgresWebApplicationFactory` shared across the whole suite via an xUnit collection fixture (one container per test run, tests serialized against it). 8 tests across 4 classes, one per SRS-named category: product retrieval, product search, order creation (confirms stock really decrements in Postgres, pinned to specific SKUs per test to avoid two tests racing the same row), and AI tool execution (`POST /api/auth/login` → real token → `POST /api/ai/admin-assistant` with `IAiProvider` swapped for a scripted fake via `WithWebHostBuilder`/`ConfigureTestServices` - no live Anthropic calls in the automated suite, consistent with how Slices 9-11's own unit tests already avoid that) ✅
- **Frontend tests** — **Playwright**, not Vitest/RTL: SRS's own phrasing ("critical user interactions," four named cross-page journeys) describes end-to-end flows, and introducing a second frontend test framework for isolated component logic in the same slice would be scope creep beyond what SRS asks for. New `frontend/e2e/` with one spec per SRS-named priority - product browsing, cart behaviour, AI search (asserts only on structure - a results view or the graceful-unavailable fallback - never exact AI wording, extending §26's own testing philosophy to the frontend), admin functionality (unauthenticated redirect → login with the seeded dev admin → real product list). `npm run test:e2e` (`playwright.config.ts`'s `webServer` auto-starts `next dev`; Postgres + the backend are expected already running, same precondition this whole project has always been manually verified under - documented in `frontend/e2e/README.md`) ✅
- **Real bug caught by the first cart test run, not by inspection**: `cart.spec.ts` originally navigated to `/cart` via `page.goto()` (a hard browser navigation) immediately after clicking "Add to cart," and failed - the cart showed empty. Root cause: `CartContext`'s save-to-localStorage happens in a `useEffect` that fires shortly *after* the click's render commits, and a hard navigation can tear the page down before that effect flushes, racing the write. Fixed by clicking the header's "Cart" `<Link>` instead (a client-side transition, which is also the more realistic user journey) - passes reliably now ✅
- Also added `backend/SilvanoCommerce.slnx` → `SilvanoCommerce.IntegrationTests` (the `.slnx` already existed from an earlier session but only listed 4 of what are now 5 backend projects; without this, `dotnet test` from `backend/` silently ran only `Application.Tests`) ✅

Verified: `dotnet test` from `backend/` now runs both projects - 97 total (89 unit + 8 integration), all passing, zero warnings. `npm run test:e2e` - all 4 Playwright specs passing against the real local dev stack (Postgres + `dotnet run` + `next dev`).

**Slice 13 (Docker + CI/CD + Deployment) is complete for its code/config side** — infrastructure and pipelines are written and locally verified; the actual Azure provisioning still needs you to run the one-time bootstrap in `infra/README.md` yourself (real subscription, real cost, your credentials — not something done autonomously). Scope, confirmed with you: **dev stays local** via `docker-compose.yaml` (matching the roadmap's own wording); only **Staging** (`develop`) and **Production** (`main`, which already existed on `origin` but had never been promoted to) run on Azure. **Azure Container Apps** for compute (its free monthly grant is ongoing, not a 12-month trial, and it scales to zero — App Service's free tier doesn't support custom containers at all). **Bicep** for IaC (Azure-native, no external state backend).

- **Cost-minimizing choices, all explicit tradeoffs**: one shared Postgres Flexible Server (Burstable B1ms) across both environments with two separate databases, not two full servers (halves DB cost, weakens isolation — a staging connection storm could theoretically affect production's DB); **GHCR**, not Azure Container Registry, for images (free; Container Apps pulls from any OCI registry); Container Apps' own native `secrets`, not a separate Key Vault (one less resource/cost for this POC's scale — a reasonable future upgrade for rotation/auditing, not needed to correctly support this slice); `minReplicas: 0` everywhere for true scale-to-zero ✅
- **Local Docker**: `frontend/next.config.ts` gained `output: "standalone"`; new `backend/SilvanoCommerce.Api/Dockerfile` (multi-stage SDK→aspnet) and `frontend/Dockerfile` (multi-stage Node, non-root `nextjs` user, standalone output); root `docker-compose.yaml` extended from Postgres-only to all three services (`api`, `frontend`), wired together via service-name networking and a Postgres healthcheck gate ✅
- **Two real bugs caught building the Docker images, not by inspection**:
  1. The frontend image build failed outright — `next build` tries to statically prerender every page it can, and the homepage's Server Component fetch (`getProducts()`) hit `ECONNREFUSED` because no backend exists during an image build. Root cause: `lib/api-client.ts`'s `apiFetch` had no explicit cache directive, so Next.js treated routes calling it as static-eligible. Fixed by making every `apiFetch` call `cache: "no-store"` — correct anyway, since every byte this app fetches (prices, stock, orders) is live commerce data that should never be statically cached, and it has the side effect of correctly forcing every such route to dynamic rendering, which also fixes the build ✅
  2. Images built, but the running frontend container 500'd with the same `ECONNREFUSED` — `NEXT_PUBLIC_API_BASE_URL` was baked in at build time as `http://localhost:5172` (correct for the *browser*, which needs the host-mapped port), but Server Components run *inside* the frontend container, where "localhost" means itself, not the API container. Fixed by splitting the concern: `NEXT_PUBLIC_API_BASE_URL` stays the public, browser-facing URL (used by the one genuinely client-side call site, checkout, per Slice 5's CORS fix); new server-only `API_BASE_URL_INTERNAL` (no `NEXT_PUBLIC_` prefix, so never bundled into client JS, read fresh at runtime, not baked in) gives Server Components the real Docker-network address (`http://api:8080` in compose; the Container App's internal address in Azure). `lib/api-client.ts` picks between them via `typeof window === "undefined"` ✅
  3. **Also picked up while here**: the Slice 6 PR review's deferred finding #1 — admin-user bootstrapping (`DbSeeder.SeedAdminAsync`, already idempotent) was gated behind `IsDevelopment()` alongside the dev-only demo-catalogue seeding, meaning a freshly deployed Staging/Production environment would have had no way to ever create its first admin login. Split apart in `Program.cs`: the full demo catalogue (`SeedAsync`) stays dev-only; admin bootstrapping now runs in every environment ✅
- **CI/CD**: `.github/workflows/ci.yml` (every PR/push — `dotnet test` across both backend test projects, since GitHub's Ubuntu runners have Docker preinstalled so `Testcontainers.PostgreSql` works there identically to local; frontend `tsc --noEmit` + `lint`; Playwright e2e deliberately excluded from CI for this slice — orchestrating the full stack inside a runner is a bigger lift than this slice needs). `deploy-staging.yml` (push to `develop`) / `deploy-production.yml` (push to `main`, using a GitHub Environment so "required reviewers" can gate it behind manual approval) — both build+push images to GHCR then run the Bicep deployment, authenticating via **OIDC** (no stored Azure client secret/password at all, just IDs) ✅
- **The one real cross-cutting constraint, documented rather than fought**: the frontend's API URL is baked in at Docker build time, but the API Container App's URL doesn't exist until Azure creates it. `infra/README.md` documents the one-time two-pass bootstrap this requires per environment (deploy the API once with a placeholder frontend image → read the API's real FQDN → rebuild the frontend with that URL baked in → deploy for real); every deploy after that first bootstrap is fully automatic via the GitHub Actions workflows, since the API's FQDN is stable once the Container App exists ✅

Verified live: `docker compose up --build` brings up Postgres + API + frontend together from one command; confirmed real product data renders, the admin-login redirect/auth chain works, and CORS still works for the one client-side (checkout) call site. **All 4 Playwright e2e specs pass against this fully-containerized stack** (not the manually-run dev servers) — the strongest verification this slice got. Backend: 97/97 tests still passing after the `Program.cs`/`DbSeeder` changes. The Bicep templates themselves are **not yet validated against real Azure** — neither the Azure CLI nor the standalone Bicep CLI is available in this session's environment, so `az bicep build` / `az deployment group what-if` should be the first thing run against them during the real bootstrap, before trusting `az deployment group create` to actually provision anything.

**Post-Slice-13 addition: storefront redesign** (PR #20, merged) — clean/minimal look (Fraunces/Inter fonts, warm ivory palette, one terracotta accent), a real store nav (categories, cart, admin login entry), and image-placeholder boxes everywhere a product photo belongs — at the time, no image field/upload mechanism existed yet (see below).

**Post-Slice-13 addition: product image upload + storage** — closes the gap the redesign's placeholders were deliberately left open for. One image per product (not per-variant, not a gallery — matches how the placeholder was already used).
- Domain/Persistence: `Product.ImageUrl` (nullable), migration `AddProductImageUrl` ✅
- Application: `Application/Images/IImageStorage` abstraction (same shape as `IAiProvider` — Application defines the port, Infrastructure implements it); new `ProductImageService` (deliberately separate from `ProductService`, matching the existing `ProductVariantService`/`InventoryService` precedent of one service per sub-concern — avoided widening `ProductService`'s constructor, which would have touched 4 other test files that construct it directly). Validates content-type against an allowlist (`image/jpeg`/`png`/`webp`) at the real system boundary, deletes the old blob on re-upload so replacing an image never orphans one ✅
- Infrastructure: `AzureBlobImageStorage` (`Azure.Storage.Blobs`), public-read blob container (`product-images`) — product photos are public catalogue data, same trust level as everything else `GET /api/products` already returns ✅
- API: `POST`/`DELETE /api/products/{id}/image`, both `[Authorize(Policy = "Admin")]`, multipart upload via `IFormFile`, `[RequestSizeLimit(5_000_000)]` ✅
- **Real bug caught live, not by inspection**: the first working version stored `ImageUrl` as whatever URI the Blob SDK itself resolved — inside Docker that's `http://azurite:10000/...` (the Azurite *service name*, only resolvable container-to-container), so the browser could never load it, even though the admin upload itself "succeeded." Same shape of bug as Slice 13's `NEXT_PUBLIC_API_BASE_URL`/`API_BASE_URL_INTERNAL` split. Fixed with a new `ImageStorageOptions.PublicBaseUrl` — when set, overrides just the *returned* URL's host (not the connection string the SDK itself uses to talk to Azurite); docker-compose sets it to `http://localhost:10000/devstoreaccount1` (the host-mapped port, correct for a browser outside the Docker network), while real Azure environments leave it unset since a Storage Account's real blob endpoint is already a single publicly-resolvable hostname ✅
- Local dev: new `azurite` service in `docker-compose.yaml` (Microsoft's official Storage emulator), so dev/staging/production all exercise the exact same `AzureBlobImageStorage` code path — no divergent storage logic for local vs. cloud ✅
- Azure: `infra/environment.bicep` gained a per-environment `Microsoft.Storage/storageAccounts` + blob container (per-environment, not shared like Postgres — storage accounts are cheap, and this keeps staging uploads from ever mixing with production's); connection string resolved via `listKeys()` on the resource `environment.bicep` itself just created, exactly mirroring the existing `logAnalytics.listKeys()` pattern — no new GitHub secret needed, it provisions automatically on the next deploy. Verified `az bicep build` compiles cleanly with the new resource and dependency ✅
- Frontend: `ProductCard` and the product detail page's main image render the real `<img>` when `imageUrl` is set, falling back to the exact placeholder box the redesign built otherwise; `lib/api-client.ts`'s `apiFetch` skips its default JSON `Content-Type` for `FormData` bodies (needed for the multipart upload, doesn't touch any existing JSON call site); new admin `ProductImageUpload` component on the product edit page (upload + remove, with a live thumbnail) ✅
- Testing: 7 new `ProductImageServiceTests` using a fake `IImageStorage` (upload sets `ImageUrl`, re-upload deletes the old blob, unsupported content-type rejected, nonexistent product → 404, remove clears `ImageUrl` and is a no-op when there's nothing to remove) — 96 backend unit tests total, all passing; 8/8 integration tests still passing (migration applies cleanly against real Postgres) ✅

Verified live end-to-end against the real local Docker stack (including the new `azurite` service): uploaded a real PNG for a real seeded product via `curl` exactly as the admin UI would, confirmed the returned URL is genuinely browser-reachable (not just API-reachable), confirmed it renders on both `/products` and `/products/{id}`, confirmed re-uploading deletes the orphaned old blob (`404` on the old URL afterward), and confirmed deleting the image clears `ImageUrl` and the placeholder box reappears. All 4 Playwright e2e specs still pass unchanged.

**Slice 14 (Documentation + Portfolio) is complete:**
- Found both `docs/PRD.md`/`docs/SRS.md` were written Oct 7, before any code existed, and never
  touched again — README.md referenced `docs/architecture.md`/`docs/decisions/`, neither existed;
  SRS §35's five ADRs were one-line stubs. Confirmed with the user: keep PRD/SRS as the Day-1
  artifact (good portfolio signal), add a concise "As Built" section to each instead of a full
  rewrite ✅
- New `docs/decisions/` — all 10 ADRs are real documents now (Context/Decision/Consequences/
  Alternatives), the 5 SRS stubs expanded plus 5 covering real decisions the Day-1 SRS couldn't
  have anticipated (Azure Container Apps + Bicep, the hand-written AI tool-calling loop vs. the
  SDK's beta runner, GHCR over ACR, the shared Postgres server, Azure Blob Storage for images) ✅
- New `docs/architecture.md` (layer dependency diagram, two request-flow sequence diagrams, local
  vs. cloud deployment topology, admin-vs-customer path diagram — all Mermaid, GitHub-native) and
  `docs/AI_ARCHITECTURE.md` (the narrative behind all three AI features staying grounded in real
  data, cross-referenced to the relevant ADRs) ✅
- New `docs/API.md` (every endpoint, grounded directly in the real controllers — not written from
  memory) and `docs/TESTING.md` (consolidates backend/frontend test instructions, explicit about
  what's deliberately not automated and why) ✅
- `docs/screenshots/` created with a specific shot list and exact filenames the README already
  links to (commented out until filled in) — **not captured this session, no browser/computer-use
  tool was available**; a real, tracked gap for the user to close whenever convenient, not silently
  skipped ✅
- `README.md` fully rewritten: Mermaid system diagram (replacing stale ASCII art), Docker-first
  Getting Started (the manual non-Docker steps dated from before Slice 13's Docker workflow
  existed), accurate project structure, the real 14-slice roadmap replacing a vague unchecked
  5-phase checklist, and links to every new doc above ✅
- Small accuracy fix caught while here: `backend/CLAUDE.md`'s stack notes still said "no AI
  provider integration yet" and listed only one backend test project — both long stale, fixed ✅

**Post-roadmap addition: store settings (business-agnostic storefront)** — staging showed hair-retailer
copy despite having no catalogue, because the homepage hero/search placeholder, site metadata, header
logo, and all three AI system prompts hardcoded it (the prompts also broke this file's own
"stay business-agnostic" rule).
- New single-row `StoreSettings` entity (store name, hero eyebrow/headline/subtext, search placeholder,
  business description), migration `AddStoreSettings`. `StoreSettingsService` (in
  `Application/Settings/` — deliberately not `Application/StoreSettings/`, which would shadow the entity
  type, the same collision CLAUDE.md records for `Inventory`/`Inventories`) returns built-in generic
  defaults when no row exists, so staging/production/any new customer environment is generic with no
  seeding step. Local dev seeds the hair-branded copy (separately from the catalogue's "already seeded"
  check, so existing dev DBs get it too) ✅
- AI prompts: `const string System` → `Build(businessDescription)`; the three AI services read it from
  `StoreSettingsService`. Two new tests assert the prompt the provider receives contains the configured
  description and, with no settings, never says "hair" ✅
- API: `GET /api/store-settings` (public), `PUT` (Admin). Frontend: homepage, `generateMetadata()` in
  `app/layout.tsx` (title = store name, description = hero subtext), header logo, and a new
  `/admin/settings` form ✅
- 10 new tests (5 `StoreSettingsServiceTests`, 2 AI prompt assertions, existing AI tests updated for the
  new constructor parameter) — 103 unit + 8 integration, all passing. Verified on the local Docker stack:
  401 without a token, 400 on a blank field, an admin edit immediately reflected on the homepage and
  title, and the real `/admin/settings` form driven end-to-end in a browser ✅

**Post-roadmap addition: admin UX polish** —
- Categories can be reactivated (`CategoryService.ReactivateCategoryAsync`, `POST /api/categories/{id}/reactivate`, Admin) — the "deactivate only" stance from Slice 7 reversed at the user's request. Products and variants still have the same deactivate-only gap; not changed here.
- Shared `components/layout/BackLink.tsx` on every admin page that lacked a way back (list pages → Admin, product new/edit → Products, order detail → Orders, login → store).
- Image placeholders sized sensibly: product grids use `auto-fill` instead of `auto-fit` (with only 1-3 products, `auto-fit` stretched each card to fill the row — "You may also like" cards were rendering at 514×643); category tiles are compact text tiles (categories have no images); hero is 4:3 instead of 4:5; product detail image capped at 448px. Measured in a browser before/after, not eyeballed.

**Post-roadmap addition: product/variant reactivation + one storefront-visibility rule** —
- Products and variants can be reactivated (`POST /api/products/{id}/reactivate`, `POST /api/products/{productId}/variants/{variantId}/reactivate`), matching categories.
- **Visibility rule**: a product is public (list, detail, AI search, recommendation candidates) and orderable only if the product **and** its category are active. Before this, every public path checked only the product — and `GetProductByIdAsync` checked nothing at all, so a deactivated product's detail page loaded publicly by URL, and `OrderService.CreateOrderAsync` checked only the variant, so a variant of a deactivated product (or one in an inactive category) could still be ordered. `GetProductByIdAsync`'s parameter is renamed `includeInactiveVariants` → `includeInactive` since it now gates the product too. Deactivating a category deliberately does **not** cascade to its products' own `IsActive`, so reactivating the category restores exactly what was visible before.
- Reactivating a product in an inactive category is rejected (`ValidationException` → 400), same rule create/update already enforced. The admin products list shows the message, and badges active products hidden by an inactive category ("Hidden: category inactive").
- ~~Known: the product detail page blocks for the full AI recommendations call~~ — fixed later: `RecommendedProducts` is wrapped in `<Suspense fallback={null}>`, so the page streams (first byte 0.03–0.16s vs 2.0–2.6s before, measured on the Docker stack) and recommendations arrive ~2s later.

**Post-roadmap: onboarding (multi-tenant platform), Phase 1 of 4 — tenancy foundation, complete.** The approved
plan (self-service store signup, Owner + Staff roles, optional per-store customer accounts, real email via Azure
Communication Services, path-based `/s/{slug}` store URLs, no platform super-admin yet) ships in four phases:
1 tenancy foundation, 2 email, 3 store-owner signup/roles/invites/admin password reset, 4 customer accounts.
Phase 1 (see ADR-011):
- `Store` entity (`Slug`, `Name`, `Status` PendingVerification/Active); `StoreId` on 9 entities via `IStoreOwned`.
  Uniqueness per store: (StoreId, Sku), (StoreId, Email) for customers and users, StoreId on StoreSettings.
  Migration `AddStores` backfills all existing rows into default store `silvano` (id `5110a000-…-000000000001`).
- Isolation lives in `SilvanoCommerceDbContext`: global query filter on every `IStoreOwned` (fails closed with no
  store), and a `SaveChanges` guard that stamps `StoreId` and refuses cross-store writes. Scoped `ITenantContext`.
  Code outside a request (seeding, admin bootstrap) must set the store explicitly — `Program.cs`'s
  `DefaultStoreDbContextAsync` does this.
- `TenantResolutionMiddleware` (after authentication, before authorization): `X-Store` header required on `/api/*`
  except `/api/stores` (400 missing / 404 unknown-or-inactive / 403 token `store_id` mismatch). JWT carries
  `store_id`. New public `GET /api/stores/{slug}`.
- Frontend: everything moved under `app/s/[store]/`; root `/` redirects to `DEFAULT_STORE_SLUG` (default `silvano`)
  until Phase 3's landing page. `apiFetch(store, path)` sends `X-Store`; admin API helpers take an
  `AdminSession { store, token }`; server actions take the store as their first, bound argument;
  `storePath(store, path)` for links, `useStore()` in client components. Admin cookie path-scoped to `/s/{slug}`;
  proxy matcher `/s/:store/admin/:path*`; cart `localStorage` key per store; store layout 404s unknown stores.
- Tests: 9 `TenantIsolationTests` on real Postgres (second store reusing a SKU and the admin email; list/detail/
  update/deactivate/order-status/orders/inventory isolation, cross-store token 403, unknown 404, missing header
  400, new-row stamping, AI admin tools only see their store). Mutation-checked: disabling the query filter fails
  10 of 17. Totals: 116 unit + 17 integration, all passing; all 4 Playwright specs pass on the Docker stack.
- Existing admin tokens lack `store_id`, so admins must sign in again after deploying this.

**Onboarding Phase 2 — email service, complete** (branch `feat/email-service`, PR targets
`feat/multi-tenant-foundation`, not `develop`; see ADR-012):
- `Application/Email/`: `IEmailSender`, `EmailMessage` (text + HTML), `EmailLayout.Build(...)` (the one shared
  layout; HTML-encodes everything), `EmailUnavailableException`. No concrete templates yet — Phase 3/4 add them.
- `Infrastructure/Email/`: `SmtpEmailSender` (MailKit), `AzureCommunicationEmailSender` (`WaitUntil.Started`),
  `UnconfiguredEmailSender`; chosen in `Program.cs` by `Email:Provider` (`Smtp` | `AzureCommunicationServices` |
  unset). Dev: `appsettings.Development.json` → `localhost:1025`; docker-compose adds `mailpit` (UI
  `localhost:8025`) and overrides `Email__Smtp__Host=mailpit`.
- `OneTimeToken` entity + `OneTimeTokenService` (`Application/Tokens/`): SHA-256-hashed, single-use (UsedAt is a
  concurrency token), per-purpose, expiring; re-issuing cancels the previous token for that subject. Not
  `IStoreOwned` on purpose (redeemed before sign-in). Migration `AddOneTimeTokens`. `TimeProvider` registered.
- Bicep: Communication Service + Email Service + Azure-managed domain, connection string via `listKeys()`, API env
  `Email__*`. Compiles with `~/.azure/bin/bicep.exe` (no `az` CLI on this machine); the subscription needs
  `az provider register --namespace Microsoft.Communication` once (documented in `infra/README.md`).
- Tests: 12 unit (`OneTimeTokenServiceTests`, `EmailLayoutTests`) + 4 integration (`EmailDeliveryTests` sends real
  SMTP into a Mailpit Testcontainer and reads it back; `OneTimeTokenPersistenceTests` proves the concurrent-redeem
  rejection on Postgres). Totals: 128 unit + 21 integration.

**Onboarding Phase 3 — store signup, Owner/Staff, invites, admin password reset, complete** (branch
`feat/store-signup`, based on `feat/email-service`; PR targets `feat/multi-tenant-foundation`; see ADR-013):
- Roles: `UserRole { Owner, Staff }` (migration `OwnerAndStaffRoles` turns existing `Admin` rows into `Owner`, makes
  `User.PasswordHash` nullable = "invited"). Policies in `Api/Auth/Policies.cs`: `StoreAdmin` (Owner|Staff) on the
  catalogue/stock/orders/AI, `StoreOwner` on store settings + team. `User.IsStoreAdmin()` for public endpoints that
  show more to staff (`includeInactive`).
- `StoreSignupService` (`POST /api/stores`, `GET /api/stores/slug-availability/{slug}`, `POST /api/stores/verify`):
  store starts PendingVerification; store + owner + settings + token saved together; on email failure everything
  is deleted again. Slug: 3–63 chars, lowercase letters/digits/single hyphens.
- `AccountService` (`/api/auth/forgot-password` always 202, `reset-password`, `accept-invite`); tokens are only
  honoured for the request's store (`OneTimeTokenService.RedeemAsync(..., expectedStoreId)` — a mismatch doesn't
  use the token up). `TeamService` + `TeamController` (`/api/team`, Owner): list, invite (re-invite re-issues),
  remove (deletes the user; owner can't be removed).
- `TenantResolutionMiddleware` now also 401s a signed-in request whose user no longer exists in the store.
- Emailed links go to the frontend via `IAccountLinks` (Application port) → `FrontendAccountLinks` (Api) using
  `Frontend:BaseUrl` (required at startup; dev `http://localhost:3000`, Bicep sets the frontend FQDN).
- Rate limit `email-sending` (5 per IP per 15 min; dev 30; tests 1000) on signup + forgot-password, with
  `UseForwardedHeaders` for the Container Apps ingress IP. `Admin__Email` bootstrap now Development-only; the
  `adminEmail`/`adminPassword` Bicep params, workflow args and GitHub secret/variable docs are removed.
- Frontend: `/` is now a platform landing page and `/signup`, `/signup/verify` live in route group `app/(platform)`
  (own header, no store). `platformFetch` for store-less calls. Store admin gained `forgot-password`,
  `reset-password`, `accept-invite` (all public in `proxy.ts`) and owner-only `team`; settings is owner-only
  (`requireOwner`). `startAdminSession` sets the path-scoped cookie for login/verify/accept. Emailed links open a
  form with a confirm button (scanner-safe). Incidental fix: `apiFetch` now treats any empty body as no content
  (a `202` with no body used to throw on `.json()`).
- Tests: 29 unit (`StoreSignupServiceTests`, `AccountServiceTests`, `TeamServiceTests`) + 7 integration
  (`StoreOnboardingTests`, `RateLimitTests`) — mutation-checked: disabling the removed-user check fails the staff
  test. New Playwright `onboarding.spec.ts` follows real Mailpit emails end to end. Totals: 157 unit + 28
  integration + 5 e2e, all passing.

**Onboarding Phase 4 — customer accounts, complete** (branch `feat/customer-accounts`, PR targets
`feat/multi-tenant-foundation`; see ADR-014). With it, all four onboarding phases are done; the foundation branch
then goes to `develop` via PR #26.
- `Customer` gains nullable `PasswordHash` + `EmailVerifiedAt` (migration `CustomerAccounts`). An account is the
  existing guest customer row (matched case-insensitively by email, same as checkout) plus a password, so past
  guest orders appear automatically.
- Email-first registration: `CustomerAccountService.RegisterAsync` takes only name + email and emails a
  set-password link (purpose `CustomerEmailVerification`, 24h); an existing account gets a sign-in reminder with a
  reset link instead. Register/login/forgot never reveal whether an address has an account.
- `ITokenGenerator.Generate(TokenSubject)` (was `Generate(User)`), `TokenSubject.For(User|Customer)`; role
  `Roles.Customer`; `Customer` policy. `TenantResolutionMiddleware` checks customers (with a password) for customer
  tokens, users otherwise. `OrderService.GetOrdersForCustomerAsync`. `CustomerAccountController` at `/api/account`
  (register + forgot-password rate-limited).
- Frontend: `features/account/` (session: separate `silvano-customer-token` cookie path-scoped to `/s/{slug}`;
  `getCustomer`, `requireCustomer`; actions; `CustomerContext` filled by the store layout). Pages
  `/s/[store]/account` (orders, sign out), `/account/login|register|set-password|forgot-password|reset-password`.
  Header shows "Sign in" or the shopper's first name; checkout prefills name and fixes email when signed in.
  `LoginForm`/`ForgotPasswordForm` now take their action as a prop (shared by admin and customer pages).
- Tests: 12 unit (`CustomerAccountServiceTests`) + 6 integration (`CustomerAccountTests`: guest order appears only
  after the link is used, own orders only, customer token 403 on staff endpoints and vice versa, reset). New
  Playwright `customer-account.spec.ts`; Mailpit helpers shared in `e2e/helpers/mailpit.ts`. Totals: 169 unit +
  34 integration + 6 e2e, all passing.

**Post-onboarding: faster product pages + abandoned signup cleanup** (branch `feat/faster-pages-and-signup-cleanup`):
- Product detail page streams instead of waiting for the AI recommendations call (see the Suspense note above).
  Gotcha found while measuring: `docker compose up --build` once served a stale frontend build (cached layers);
  `docker compose build --no-cache frontend` fixed it. Check the change is actually in the container before
  measuring.
- `AbandonedSignupService` (Application) + `AbandonedSignupCleanup` hourly `BackgroundService` (Api): deletes
  PendingVerification stores whose 24h verification link expired (store, owner, settings, links), each in its own
  scope with that store set as current; skips any that hold catalogue/customer/order data. Queries name the store
  explicitly on top of the store filter. `StoreSignupService` now sets `StoreId` explicitly on the owner and
  settings. Tests: 7 unit (`AbandonedSignupServiceTests`), 2 integration (`AbandonedSignupCleanupTests`, runs the
  real job once against Postgres). Totals: 176 unit + 36 integration + 6 e2e.

**Beta B1 — cost + abuse protection, complete** (branch `feat/beta-cost-abuse-protection`; ADR-015):
- Caller identification decided with the user: the frontend forwards the shopper's IP (`X-Client-IP`, last
  `X-Forwarded-For` entry) with `X-Frontend-Key` from server-side calls (`shopperHeaders()` in
  `lib/api-client.ts`, env `FRONTEND_PROXY_KEY`); `Api/RateLimiting/TrustedClientIpMiddleware` honours it only when
  the key matches `Frontend:ProxyKey` (constant-time). Bicep generates the key per deployment (`newGuid()` param
  default) for both apps; docker-compose uses a dev-only value. This also fixes the email-sending limit, which had
  been one shared bucket on staging.
- `Api/RateLimiting/AiRateLimiting`: `[AiRateLimit(AiEndpoint.X)]` on the AI actions; a chained global limiter —
  per caller (IP for search 10/min and recommendations 30/min; user for the admin assistant 30/hour) plus a per-store
  ceiling for AI search (200/hour). All configurable under `RateLimiting:*`.
- `IRecommendationCache` (Application, optional constructor param on `AiRecommendationService`) →
  `MemoryRecommendationCache` (Infrastructure, `IMemoryCache`, 1h, key = store + product): caches only the AI's chosen
  ids; products are reloaded fresh each time; failures aren't cached.
- Search page shows "searched a lot... wait a minute" on 429 instead of the outage message.
- Tests: 4 unit (`AiRecommendationCacheTests`), 6 integration (`AbuseProtectionTests`: forwarded IP honoured only
  with the key, per-shopper and per-store AI search limits, per-user assistant limit, recommendations cached).
  Mutation-checked (removing the middleware fails 2). Verified through the real frontend on Docker with a
  temporarily lowered limit: shopper A limited, shopper B not. Totals: 180 unit + 42 integration + 6 e2e.

**Beta B2 — demo store, complete in code** (branch `feat/beta-demo-store`):
- Decided with the user: a **fashion boutique** ("Marula Lane", fictional), **free stock photos**, loaded by a
  **script through the admin API** (no demo-only code in the deployed app), into its **own store at
  `/s/marula-lane`** (first planned for `silvano`; the user corrected that — the demo must not replace an existing
  store). The landing page's "See a demo store" link reads `DEMO_STORE_SLUG` (default `marula-lane`; renamed from
  `DEFAULT_STORE_SLUG`, which dated from Phase 1's root redirect), set in docker-compose and in Bicep
  (`demoStoreSlug` param); the link is hidden when no such store exists.
- Prerequisite found and fixed first: variants had no size. `ProductVariant.Size` (nullable, max 50; migration
  `AddVariantSize`), through `ProductVariantDto`, create/update requests (`Size` last, optional), `ProductFilter.Size`
  (+ `GET /api/products?size=`, exact case-insensitive like colour/texture), AI search criteria/prompt/schema, the
  admin assistant's `get_products` tool, recommendation summaries, and variant labels (size last: "Black / M").
  The search prompt's hair-specific category example ("Wigs, Bundles") is now generic. Frontend: types, admin
  `VariantForm` Size input, picker labels, search "Searching for" line. `features/products/variant-order.ts`
  `sortVariants()` orders variants for display (colour, then sizes XS→XL / numeric ascending), used by the
  storefront picker and the admin product page — the API returns storage order, which shifts after updates.
- Homepage hero shows one of the store's own product photos (preferably one not in "Featured"), anchored to the
  top; the placeholder box remains only for stores without photos.
- `scripts/demo-store/`: `catalogue.json` (6 categories, 13 products, 44 variants with colour/texture/size and
  stock incl. low/sold-out, store settings), `images/` (13 CC0 photos, ~1000px, from StockSnap and rawpixel's CC0
  collection via the Openverse API; Unsplash blocks bots, Pexels needs a key, Flickr "CC0" uploads were often
  reposted brand shots so were excluded), `PHOTO-CREDITS.md`, `seed.mjs` (Node 22+, no deps; signs in as the owner,
  idempotent by name/SKU, stock only for new variants unless `--reset-stock`, photos only where missing unless
  `--replace-images`), `README.md` with the exact staging command.
- Tests: 5 unit (`VariantSizeTests`: create/update keep size, size filter case-insensitive, size+colour must match
  the same variant, label "Black / M", AI search passes size). Verified locally on a fresh signed-up store: first
  run created 13 products/44 variants/13 images, second run updated without duplicating, size filters correct,
  screenshots of home/listing/detail reviewed. Totals: 185 unit + 42 integration + 6 e2e.

**Beta B3 — order emails, complete** (branch `feat/beta-order-emails`):
- After an order is saved, `OrderService` (optional `OrderNotificationService` constructor param, like the
  recommendation cache) calls `OrderNotificationService.QueueOrderPlacedAsync`, which builds a confirmation to the
  shopper and a new-order alert to each **Owner with a password** (not staff, not pending invites) and queues them.
  It never throws (logs instead) and uses `CancellationToken.None`, since a saved order's emails shouldn't depend on
  the client staying connected. Store name comes from store settings (what shoppers see), falling back to `Store.Name`.
- `OrderEmails` templates (on `EmailLayout`): item lines "2 × Name (variation): R1798.00", total, "No payment has been
  taken for this order.", links via `IAccountLinks.CustomerOrders(slug)` (→ `/s/{slug}/account`) and
  `AdminOrder(slug, id)` (→ `/s/{slug}/admin/orders/{id}`). Money formatted like the storefront (`R1499.00`).
- `IEmailOutbox` (Application) → `ChannelEmailOutbox` (Infrastructure, bounded 1,000, drops when full) drained by
  `Api/Email/EmailOutboxWorker` (BackgroundService, 30s timeout per send, failures logged). Best effort and
  in-memory by design — see ADR-012. Account emails stay inline.
- Tests: 6 unit (`OrderNotificationTests`: shopper confirmation content, owner-only alert, store-settings name,
  rejected order queues nothing, full/broken queue never fails the order), 3 integration (`OrderEmailTests`: both
  emails delivered through the real queue/worker, broken provider → order still 200, hanging provider → order
  still fast). `customer-account.spec.ts` now also waits for the real confirmation in Mailpit. Both emails reviewed
  as rendered in Mailpit. Totals: 191 unit + 45 integration + 6 e2e.

**Beta B4 — beta labelling, complete** (branch `feat/beta-labelling`):
- `components/layout/BetaBanner.tsx`, rendered at the top of the root layout, so it's on every page: the platform
  landing/signup, every storefront, and admin. Amber (`warning` colours), one line on desktop, wraps on mobile:
  "Beta · This is a test version of Silvano Commerce. Orders are test orders and no payment is taken."
  `BETA_BANNER=off` on the frontend hides it; it calls `connection()` so the setting is read per request (no
  rebuild), which also makes the few previously static pages (signup, verify) render dynamically. Not set
  anywhere yet, so it's on everywhere by default.
- Checkout: a note above the button ("This store is part of a beta: your order is a test order and no payment is
  taken."), the button reads "Place test order", and the confirmation adds "This was a test order: no payment was
  taken." Not toggleable on purpose: there's no payment provider, so it stays true until payments are built.
  Order emails (B3) already say "No payment has been taken for this order."
- Verified: screenshots (desktop, mobile, checkout), banner present on `/`, `/signup`, a store and admin login, and
  absent on all of them with `BETA_BANNER=off` (no rebuild). `customer-account.spec.ts` updated for the new button
  name; all 6 e2e specs pass.

**Beta B5 — feedback + tester guide, complete in code** (branch `feat/beta-feedback`):
- Decided with the user: **Google Forms** for feedback (created under the user's own account; questions and setup
  steps in `docs/beta/feedback-form.md`), and an **in-app tester guide**.
- `app/(platform)/beta/page.tsx` (`/beta`): what Silvano Commerce is, 8 things to try (demo store, sign up, store
  settings, products/variants/photos/stock, test order + emails, run the store + AI assistant, invite staff, shopper
  account), what to tell us, and "Good to know" limitations. Buttons: create a store, demo store (if it exists),
  feedback (if set). "Beta stores may be cleared before the platform launches" is stated there — confirm/adjust if
  that's not the intent.
- `lib/beta.ts`: `TESTER_GUIDE_PATH`, `feedbackUrl()` (reads `FEEDBACK_URL` per request; only `https://` links count,
  anything else hides the feedback buttons). The beta banner gained "Tester guide" and "Give feedback" links; the
  landing page links to the guide.
- Infra: Bicep `feedbackUrl` param → frontend `FEEDBACK_URL`; both deploy workflows pass
  `${{ vars.FEEDBACK_URL || 'none' }}` (never an empty parameter). Set it with
  `gh variable set FEEDBACK_URL --body 'https://forms.gle/...'`; the next deploy picks it up.
- Verified: screenshots of `/beta` (desktop + mobile) with a sample feedback URL; feedback buttons hidden and guide
  links present without one; all 6 e2e specs pass.

**Post-beta-B5: image caching** (branch `feat/image-caching`), done at the user's request after reviewing what's
cached. Deliberately unchanged: all API data stays `no-store` (live prices/stock/orders), recommendations already
cache AI picks (B1), Next's hashed JS/CSS/fonts are already long-cached; store settings/categories/store lookup
were judged not worth caching at beta scale (admin edits would show late).
- `AzureBlobImageStorage` uploads with `Cache-Control: public, max-age=31536000, immutable` (safe: every upload gets
  a new blob name and replacing a photo changes the URL). Photos uploaded earlier lack it until re-uploaded
  (`seed.mjs --replace-images` for the demo store).
- `components/ProductImage.tsx` wraps `next/image` (`fill`, `sizes`, optional `priority`): product cards
  (`(max-width: 600px) 100vw, 300px`), product page (`priority`), homepage hero (`priority`, `object-top`), admin
  thumbnail. `next.config.ts` `images`: remotePatterns for `**.blob.core.windows.net/product-images/**` and local
  Azurite, `minimumCacheTTL` 31 days, `unoptimized` when `NEXT_IMAGE_UNOPTIMIZED=true` (Docker build arg, set in
  docker-compose: the optimizer runs inside the container, where Azurite's `localhost:10000` isn't reachable), and
  `dangerouslyAllowLocalIP` only under `next dev` (Next 16 blocks optimizing private-IP images).
- Verified with `next dev` against local Azurite: a card photo came back as 28 KB WebP instead of the 112 KB JPEG
  original (75% smaller; full-size uploads shrink far more); blob header confirmed after re-upload; grid screenshot
  unchanged; 191 unit + 45 integration + 6 e2e pass. The production-build cache headers on `/_next/image` can only
  be confirmed on staging.

**Beta B6 — monitoring, complete** (branch `feat/beta-monitoring`):
- API health checks (`Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore`): `/health/live` (no
  checks — the process answers) and `/health/ready` (`database` check, tag `ready`), both outside `/api` (no
  X-Store) and returning only Healthy/Unhealthy. Frontend `app/healthz/route.ts` (`{status:"ok"}`, doesn't call the
  API).
- Bicep probes: API Startup `/health/live` (5s × 60 = 5 min, migrations), Liveness `/health/live` (30s × 3),
  Readiness `/health/ready` (15s × 3); frontend Startup/Liveness `/healthz`. A database outage fails readiness only,
  so replicas leave rotation rather than restart-loop — verified locally by stopping Postgres (ready 503, live 200).
- Alerts (only when `alertEmail` param != 'none'; workflows pass `${{ vars.ALERT_EMAIL || 'none' }}`; the GitHub
  variable is set to silvanosolution@gmail.com): action group `ag-<prefix>`; `scheduledQueryRules` over
  `ContainerAppConsoleLogs_CL` for the API's `fail:`/`crit:` lines (15 min, `skipQueryValidation` so a fresh
  environment without the table yet deploys); `metricAlerts` for >5 `Requests` with `statusCodeCategory` 5xx in 15 min
  on each app. Needs the `Microsoft.Insights` provider registered (documented in `infra/README.md`, "Monitoring").
- Tests: 3 integration (`HealthCheckTests`: both endpoints healthy without a store header; a failing ready-tagged
  check gives ready 503 / live 200). Totals: 191 unit + 48 integration + 6 e2e. The alert rules themselves can
  only be verified in Azure after deploy.

**Beta B7 — payments, PayFast sandbox, complete in code** (branch `feat/beta-payments`; ADR-016):
- Decided with the user: **sandbox only** (no live mode in the beta), **PayFast only**, and stores without a gateway
  keep test orders. Each store connects its own account, and the platform never holds money (no PASA TPPP).
- Domain: `PaymentStatus` (`NotRequired | AwaitingPayment | Paid`, separate from `OrderStatus`); `Order` gains
  `PaymentStatus`, `PaymentProvider`, `PaymentReference`, `PaidAt`; `StorePaymentSettings` (store-owned, one per store:
  provider, merchant id, encrypted key and passphrase). Migration `AddPayments` (existing orders backfilled
  `NotRequired`; also adds `DataProtectionKeys`).
- Application `Payments/`:
  - Ports `IPaymentGateway`, `ISecretProtector`, `IPaymentLinks`.
  - `PaymentSettingsService` (save/test merchant/disconnect; secrets never returned).
  - `PaymentCheckoutService`, used by `OrderService` (optional constructor param): an order at a store with PayFast is
    `AwaitingPayment`, its DTO carries `payment {provider, actionUrl, fields}`, and its emails wait.
  - `PaymentService`:
    - `HandleNotificationAsync`: finds the order's store via `IgnoreQueryFilters`, sets it, verifies, checks the
      amount, is idempotent, then marks Paid and queues the emails. A payment after release is flagged and stock is
      not re-reserved.
    - `ReleaseUnpaidAsync`: reuses `UpdateOrderStatusAsync(Cancelled)`.
    - `FindExpiredUnpaidAsync`.
  - `OrderEmails` say "Paid with PayFast. This was a sandbox test payment…" for paid orders.
- Infrastructure:
  - `PayFastGateway`, following PayFast's PHP SDK: PHP-style urlencode, fixed field order, MD5 plus passphrase; ITN
    signature over the posted order, merchant check, `/eng/query/validate`. No source-IP check (ADR-016).
  - `DataProtectionSecretProtector`, with keys in Postgres (`PersistKeysToDbContext`).
  - `System.Security.Cryptography.Xml` pinned to 10.0.15, since Data Protection pulls a vulnerable 10.0.12.
- Api:
  - `PaymentsController` (`/api/payments/method`, `/orders/{id}`, `/orders/{id}/release`).
  - `PaymentNotificationsController` (`POST /api/payment-notifications/{provider}`): no `X-Store`, exempted in
    `TenantResolutionMiddleware`. `[RawFormBody]` keeps MVC from consuming the body, because the signature depends
    on field order.
  - `StorePaymentsController` (Owner).
  - `UnpaidOrderExpiry` (every 5 min, `Payments:UnpaidOrderMinutes` = 60).
  - `FrontendPaymentLinks`.
  - `Api:PublicBaseUrl` is required at startup (dev `localhost:5172`; Bicep builds it from the environment's
    `defaultDomain`; compose reads `API_PUBLIC_BASE_URL` for a tunnel).
  - The API refuses a non-sandbox `Payments:PayFast:BaseUrl`.
- Frontend:
  - Cart: "Pay with PayFast" and a sandbox note when the store has a provider. It auto-posts the signed form
    (`goToPayment`) and keeps the cart.
  - `/s/[store]/checkout/complete`: asks the API until Paid, up to about 30s, then clears the cart.
  - `/s/[store]/checkout/cancelled`: releases the order.
  - Owner-only `/admin/payments`: test merchant button, own sandbox account form, disconnect.
  - `PaymentBadge` on the admin order list and detail ("Paid after cancelling: refund in PayFast").
  - Banner, tester guide ("Take a test payment") and feedback form (which gateway?) updated.
- Tests: 20 unit (`PaymentServiceTests`, `PaymentSettingsServiceTests` with a scripted gateway) and 18 integration:
  - `PayFastGatewayTests`: signatures computed independently in Node.
  - `PaymentFlowTests`: own store, faked validate call, ITN without `X-Store` → Paid → email, forged ITN, release
    across stores, expiry job, owner-only access, encrypted credentials plus keys in the DB.

  A mutation check (signature check and amount check switched off) failed 4 tests. The new Playwright
  `payments.spec.ts` signs up its own store and stubs PayFast's page with `page.route`. Totals: 211 unit +
  66 integration + 7 e2e, all passing on the Docker stack.
- Checked against the real PayFast sandbox: an API-signed form was accepted (redirect to its payment page), and the
  same form with the amount changed was rejected ("signature does not match"). **Still to do on staging after merge:**
  a real sandbox payment, so PayFast's ITN reaches the Container App and the order turns Paid.
- Local dev note: the "silvano" store's Straight Bundle had been deactivated in the local dev DB (from earlier
  manual testing), which broke the e2e specs; it was reactivated through the admin API.

**Post-beta-B7: configurable storefront sections + YouTube videos** (branch `feat/storefront-videos`; ADR-017) —
scoped in for a real organiser (a DJ/promoter selling tickets, merch and other products; they also sell on Quicket,
Fixr and at the door). Decided with the user: build natively rather than integrate Quicket/Fixr; Silvano Commerce
sells its own allocation per ticket type (stock), no syncing; keep only Silvano Commerce buyers (existing
`Customer` rows); videos are YouTube links. The user's brief then ruled out, for now, scannable ticket emails, door
scanning/sales, event dates/venues, seating and attendees: tickets are ordinary products.
- Homepage sections: `StoreSettings.HomepageSections` (`text[]`, null = original `hero, categories, featured`) and
  `SpotlightProductId`; keys in `Application/Settings/HomepageSections.cs` and the frontend registry
  `features/storefront/sections.tsx` (+ `section-info.ts` for admin labels/presets; keep both sides in sync). New
  sections `videos`, `spotlight` (one product large; hides if not publicly visible), `shelves` (a row per category).
  `PUT /api/store-settings/homepage` (Owner) is separate from the text `PUT`, so the text form and
  `scripts/demo-store/seed.mjs` never reset a layout. Presets "Retail" and "Events & media". Today's homepage markup
  moved verbatim into `features/storefront/sections/`; no store-type branching anywhere.
- Videos: `StoreVideo` (store-owned; only the validated 11-char YouTube id, title, `DisplayOrder`, `IsActive`),
  `YouTubeVideoUrl.TryParse` (watch/youtu.be/shorts/embed/live on YouTube hosts, http(s) only), `StoreVideoService`,
  `/api/store-videos` (GET public, changes `StoreAdmin`; DELETE is a real delete, unlike products; `PUT /order`
  needs every video exactly once). Migration `AddStoreVideosAndHomepageSections`. Frontend: `/admin/videos`
  (add/edit/reorder/hide/delete), `YouTubeEmbed` click-to-play (thumbnail from `i.ytimg.com` until play, then
  `youtube-nocookie.com`), `remotePatterns` for `i.ytimg.com/vi/**`, shared `ConfirmButton`.
- Tests: unit `YouTubeVideoUrlTests`, `StoreVideoServiceTests`, layout cases in `StoreSettingsServiceTests`;
  integration `StoreVideoTests` (staff/owner/customer permissions, store isolation, `text[]` round-trip); Playwright
  `storefront-videos.spec.ts`. Mutation-checked (removing the host allowlist fails the lookalike-host test).
  Totals: 272 unit + 71 integration + 8 e2e, all passing on the Docker stack.
- Bug caught in the by-hand DJ store walkthrough (screenshots), not by the first spec: the video thumbnail box had zero
  height (`ProductImage`'s own `relative` beat the `absolute inset-0` passed in), so players showed as black boxes.
  Fixed by sizing it `h-full w-full`; the spec now asserts the thumbnail's height (fails on the broken build).
- Walkthrough: a DJ store with Tickets (GA, VIP, VIP Table) and Merchandise (T-shirt in S/M/L, cap), two videos and
  the Events & media layout; a ticket + T-shirt test order (R750) placed; with the PayFast test merchant connected,
  checkout reached PayFast's real sandbox payment page. Marula Lane's homepage is unchanged.
- Events demo store "Amojo Africa": `scripts/demo-store/events/` (catalogue + 5 CC0 photos, credits), loaded by the
  same `seed.mjs` with `CATALOGUE=...`; `seed.mjs` also applies an optional `homepage` layout (spotlight by product
  name). Videos are added by hand. No black cap photo was usable, so the cap is Blue (`SS-CAP-BLU`).
- ~~Known: the hero shows the cap for Amojo Africa~~ — fixed by the hero image choice below.
- Next, decided with the user: customer relationships (Event → Customer → Data → Relationship → Next Event) as their
  own slices — first a Customers admin view + marketing consent (POPIA: consent must be captured from the first real
  sale), then an `Event` entity, then next-event outreach.
- Known before the organiser's first real release: the order email is a receipt, not a scannable ticket; possible
  overselling under simultaneous orders (stock reservation is the first post-beta candidate); live payments.

**Post-videos: hero image choice + resend confirmation email** (branch `feat/hero-image-and-resend-email`):
- `StoreSettings.HeroProductId` (migration `AddHeroProduct`), on `PUT /api/store-settings/homepage` (optional third
  field, checked against the store like the spotlight; the layout is saved as a whole, so leaving it out clears it).
  `HeroSection` uses that product's photo when it's visible and has one, else the old automatic pick. Admin "Hero
  image" dropdown (products with photos only). `seed.mjs` takes `homepage.heroProduct`; Amojo Africa uses the GA crowd
  photo.
- `POST /api/stores/resend-verification` (`{slug, email}`, platform route, `email-sending` rate limit, always 202):
  `StoreSignupService.ResendVerificationAsync` re-issues the link only for a still-pending store and its owner's
  email, and saves the new token only after the email is sent (a failed send keeps the old link). The abandoned-signup
  cleanup now also skips a pending store that has an unused, unexpired verification link, so a resent link gets its
  full 24h. Frontend: "Resend email" button on the "Check your email" screen, `/signup/resend` page (linked from
  `/signup` and from an expired-link error).
- Prompted by staging: a signup email never arrived (likely the Nov 12–13 Microsoft outage) and the store had to be
  activated in the database by hand.
- Tests: 8 unit (hero product save/clear/reject; resend new link replaces old, wrong email/unknown/open store send
  nothing, failed send keeps old link; resent link keeps the signup alive), integration (`StoreOnboardingTests`
  resend over HTTP; hero product round-trip + cross-store rejection in `StoreVideoTests`; `AbandonedSignupCleanupTests`
  now also backdates the link), Playwright `resend-verification.spec.ts`. Mutation-checked (dropping the valid-link
  rule fails the cleanup test). Verified by hand on Docker: hero follows the dropdown both ways. Totals: 280 unit +
  72 integration + 9 e2e.

**Post-videos: site footers + store contact details** (branch `feat/site-footer`):
- `StoreSettings` gains `ContactEmail`, `ContactPhone`, `WhatsAppNumber`, `Address`, `InstagramUrl`, `FacebookUrl`,
  `TikTokUrl`, `YouTubeUrl` (all nullable; migration `AddStoreContact`). `StoreContactDetails` (Application/Settings)
  is both the DTO's `Contact` and the request for the new `PUT /api/store-settings/contact` (Owner, replaced as a whole,
  separate from the text `PUT` so the text form and `seed.mjs` never clear it). `StoreContactRules.Normalise`: trims,
  blanks to null, email check, phone 6-15 digits, WhatsApp must start with `+`, each social link must be on that
  platform's hosts (www./m. allowed) with a profile path, stored as https.
- `components/layout/StoreFooter.tsx` in the store layout (so admin pages have it too): store name + hero subtext,
  Shop (all products + up to 6 categories), Your account (account, cart), Contact (mailto, tel, wa.me, address,
  social links; hidden when empty), "© year store · Powered by Silvano Commerce". `PlatformFooter.tsx` in the
  `(platform)` layout (create store, demo store if it exists, tester guide, feedback if set). Admin
  `StoreContactForm` under store settings.
- Bug caught by the new e2e spec: React 19 resets a form after its action, so a refused save wiped the owner's other
  entries. The contact form now returns the submitted values and remounts (key per attempt). The text settings form
  and other admin forms still have this behaviour on errors; not changed here.
- Existing specs clicked `getByRole("link", { name: /Cart/ })`, which now also matches the footer's Cart link; scoped
  to the header.
- Tests: 25 unit (`StoreContactRulesTests`, contact cases in `StoreSettingsServiceTests`), 1 integration (owner-only,
  public read, per-store, bad link 400), Playwright `store-footer.spec.ts`. Screenshots reviewed (desktop, mobile
  without sideways scroll, short page with the footer at the bottom, platform footer). Totals: 305 unit + 73
  integration + 10 e2e.
- ~~Next: per-store legal pages~~ — done, see below.

**Post-videos: store policies (privacy, returns, terms)** (branch `feat/store-policies`):
- Decided: a policy only exists once the owner publishes it (nothing legal is ever shown in a store's name by
  default); owners can start from a South African template; bodies are plain text with light formatting, never HTML.
- `StorePolicy` (store-owned; `Kind` Privacy/Returns/Terms stored as a string, `Body` up to 20,000 chars, unique
  (StoreId, Kind); migration `AddStorePolicies`). `Application/StorePolicies/` (plural namespace, like
  `Inventories`): `StorePolicyService` (list in fixed order, get, save = publish/replace, delete idempotent, template),
  `StorePolicyKinds` (URL names privacy/returns/terms, titles), `StorePolicyTemplates` (POPIA privacy, returns with the
  ECT Act 7-day cooling-off and CPA 6-month faulty-goods rights, terms; filled with the store's name and contact
  details, `[...]` placeholders for the owner). `StorePoliciesController` `/api/store-policies`: GETs public,
  changes and templates Owner only; unknown kind 404.
- Bug caught by the integration test: a store whose settings row was created with defaults (e.g. by saving contact or
  layout first) has the name "Silvano Commerce", which the template would have used as the seller. The template now
  falls back to `Store.Name` whenever the settings name is the platform default.
- Frontend: `/s/[store]/policies/[kind]` (404 unless published) rendered by `features/store-policies/PolicyText.tsx`
  (own tiny parser, text only); footer bottom line links published policies; checkout says "By placing your order you
  agree to our terms and conditions and returns and refunds" for whichever of those exist; owner-only
  `/admin/policies` (`PolicyEditor`: controlled textarea, "Start from template" disabled until hydrated, publish,
  remove with confirm, "not legal advice" note, "Not published yet: ..." reminder), linked from `/admin`.
- Gotcha hit again: `docker compose up --build` served stale API and frontend images (the policies API 404'd in the
  container). Rebuild with `docker compose build --no-cache api frontend` and check a new endpoint answers before
  trusting e2e results. Repeated full e2e runs can also hit the dev signup limit (30 per 15 min); restart the API.
- Tests: 17 unit (`StorePolicyServiceTests`), 1 integration (owner-only publish/template, staff 403, unknown kind 404,
  blank 400, public read, per-store, delete), Playwright `store-policies.spec.ts` (template uses the store name,
  publish, footer link, page renders headings/lists and shows a script tag as text, checkout note, remove → 404).
  Screenshots reviewed (admin page, policy page, mobile without sideways scroll). Totals: 322 unit + 74 integration +
  11 e2e.

**Post-videos: customers + marketing consent** (branch `feat/customers`) — for every store, not only events
(the first step of the agreed customer-relationship direction):
- `Customer` gains `MarketingConsentAt` / `MarketingConsentWithdrawnAt` (migration `AddMarketingConsent`);
  `GiveMarketingConsent` keeps the first date, `WithdrawMarketingConsent` clears it and records when.
  `CreateOrderRequest.MarketingConsent` (optional, default false) at checkout; an unticked box on a later order never
  removes consent. `PUT /api/account/marketing-consent` (Customer, account holders only) to subscribe/unsubscribe.
- `CustomerService` + `CustomersController` `/api/customers`: list (search on name/email, consent-only filter, ordered
  by last order; spent excludes Cancelled and AwaitingPayment), detail with orders (StoreAdmin), and
  `marketing-list` CSV (StoreOwner; header `Name,Email,Consent given (UTC)`, BOM, formula cells prefixed `'`).
- Frontend: unticked "Send me news and offers from this store" checkbox at checkout (POPIA opt-in); "News and offers"
  on the account page; `/admin/customers` (search, consent filter, owner-only CSV link), `/admin/customers/[id]`;
  `/admin/customers/marketing-list` route handler (the token is an httpOnly cookie, so the browser can't call the API).
- Bug caught by the e2e spec: "Clear" is a client-side `<Link>`, so the GET filter form kept its old checkbox state
  and the next search silently reused it. The form is now keyed on the current filter.
- Known: no paging (fine at beta scale); a guest could tick consent for someone else's email, so marketing emails
  must carry an unsubscribe link (belongs with the outreach slice); staff can view customers, only the owner exports.
- Local gotcha: Docker Desktop's IPv6 port forwarding can hang (`localhost` → `::1` times out while `127.0.0.1`
  answers). Run Playwright with Chromium's `--host-resolver-rules=MAP localhost 127.0.0.1`,
  `NODE_OPTIONS=--dns-result-order=ipv4first`, and `API_URL`/`MAILPIT_URL` on `127.0.0.1`, or restart Docker Desktop.
- Tests: 7 unit (`CustomerServiceTests`), 1 integration (staff/owner view, consent recorded at checkout, owner-only
  export), Playwright `customers.spec.ts` (checkbox starts unticked, list/filter/search/detail, real CSV download).
  Totals: 329 unit + 75 integration + 12 e2e.

**Post-customers: drops** (branch `feat/drops`) — the "group sales, then reach those buyers" step, decided with the
user as a generic **Drop** (not an events-only `Event`): a named group of products with an optional date and place
(an event and its tickets, a launch, a collection). Grouping + audience only; sending emails is the next slice.
- `Drop` (store-owned: Name 200, Description 2000, `StartsAt` UTC nullable, Location 200), `Product.DropId` (nullable,
  at most one drop, FK `SetNull`); migration `AddDrops`.
- `DropService` (`Application/Drops/`): list, get (visible products only unless an admin asks; reuses
  `ProductService` through the new `ProductFilter.DropId`, also `GET /api/products?drop=`), create/update (zoneless time
  taken as UTC), real delete (products and orders stay, ungrouped), `SetProductsAsync` (exactly these products; moves
  one from another drop), buyers (completed orders, i.e. not Cancelled and not AwaitingPayment, with a drop product;
  `Spent` counts only the drop's products) and the drop's marketing list CSV. `MarketingListCsv` (Application/Customers)
  now builds both CSVs. `ProductDto` gained `DropId`, `ProductDetailDto` gained `Drop`.
- Products are added to a drop from the drop's page (`PUT /api/drops/{id}/products`), not from the product form, so
  `seed.mjs` (which updates products by name) can never clear a product's drop.
- `/api/drops`: create/update/products/delete/buyers `StoreAdmin`, `GET {id}` public, buyers marketing list `StoreOwner`.
  The list is public (`ListVisibleAsync`: only drops with a product on sale, upcoming soonest first, then undated, then
  past; `ProductCount` counts products on sale, `ImageUrl` = cheapest one's photo); admins get every drop with
  `includeInactive=true` (`ListAsync`). `DropService` takes an optional `TimeProvider`.
- Frontend: `/admin/drops` (list + create), `/admin/drops/[id]` (details, product checklist with "In <other drop>",
  buyers table, owner CSV via route handler, delete with confirm), public `/s/[store]/drops/[id]`, "Part of <drop> ·
  date · place" on the product page. Shoppers find drops through a `/s/[store]/drops` page (`DropCard` with a date
  tile, "Past" badge for past ones), a "Drops" link in the header (desktop and mobile) and the footer's Shop column,
  both shown only while the store has a drop with something on sale, and a new `drops` homepage section (next 3,
  "View all"), also added to the "Events & media" preset. The owner can rename drops for shoppers ("Events",
  "Collections"): `StoreSettings.DropsLabel` (nullable, max 40, migration `AddDropsLabel`; null = "Drops"), saved with
  the homepage layout (`UpdateHomepageRequest.DropsLabel`, "Name for drops" in the layout form, controlled so a refused
  save keeps it) and used by the header/footer links, the drops page heading and title, and the homepage section.
  URLs stay `/drops` and admin keeps saying drops. `seed.mjs` takes `homepage.dropsLabel`; the events demo uses
  "Events". Dates are entered and shown in South African time (`lib/drop-time.ts`, fixed
  +02:00; SA has no daylight saving). `DropForm` keeps typed values on a refused save (values + `attempt` key).
- E2E helpers `e2e/helpers/store.ts` (`openStoreWithProduct`, `guestOrder`) now shared by `customers.spec.ts` and the new
  `drops.spec.ts`. Flake fixed there: `guestOrder` waited for any "test order" text, which the checkout note matches
  before the order is placed; it now waits for the confirmation line.
- Local gotcha: Azurite has no volume, so `docker compose down` deletes uploaded photos while Postgres keeps the URLs
  (403s). Re-upload with `seed.mjs --replace-images`.
- Tests: 8 unit (`DropServiceTests`, incl. the public list's visibility/order and its photo), 1 integration
  (permissions, public list hides an empty drop, public page, product detail drop, buyers + spent, owner-only CSV,
  store isolation, delete keeps product), Playwright `drops.spec.ts` (no Drops link while empty, then header → Drops →
  card → drop → product, then renaming to "Events" through the settings form). Mutation-checked (dropping the
  cancelled-order rule fails the buyers test). Screenshots reviewed (admin detail, public drop page, product page,
  mobile without sideways scroll, drops page, homepage drops section). Totals: 338 unit + 76 integration + 13 e2e.

**Post-drops: marketing emails** (branch `feat/marketing-emails`; ADR-018) — decided with the user: the audience is a
drop's consenting buyers **or** all subscribers, the **owner only** sends, and the content is **plain text** with an
automatic drop button and a test send first.
- Domain: `MarketingEmail` (store-owned: Subject 150, Body 5000 plain text, `Audience` AllSubscribers/DropBuyers as a
  string, `DropId` FK SetNull + `DropName` snapshot, `SentByUserId`) and `MarketingEmailRecipient` (one per person:
  email/name snapshot, `Status` Pending/Sending/Sent/Skipped/Failed **as a concurrency token**, Attempts,
  NextAttemptAt, ClaimedAt, SentAt, LastError). Migration `AddMarketingEmails`.
- Application `Marketing/`:
  - `MarketingEmailService`: audience count + remaining allowance, test send inline to the owner (nothing recorded),
    queue (recipients = consenting customers at that moment; drop buyers via `DropService.GetBuyersAsync`), and a
    per-store limit of `Marketing:MaxRecipientsPerStorePerDay` (200) in any 24h.
  - `MarketingDispatchService`, used by the Api `MarketingEmailWorker` (every `Marketing:TickSeconds` 30s,
    `SendsPerTick` 5 per store; docker-compose sets 5s): finds stores with due copies (IgnoreQueryFilters, ids only),
    then per store in its own scope claims each copy (Pending → Sending, a concurrency failure means another replica
    has it), **re-checks consent** (else Skipped), sends, and on `EmailUnavailableException` retries after 1/5/15/60
    min then Failed. The round stops at the first failure. Copies stuck in Sending > 10 min go back to Pending.
  - `MarketingMessageFactory`: `EmailLayout` with `linkify` (encode, then link http(s) addresses, keep line breaks)
    and `footerLink` (the unsubscribe link shown as the word, since the token is long). Footer: "From {store}, sent
    with Silvano Commerce…", contact email (also Reply-To). Headers `List-Unsubscribe` (one-click API URL) +
    `List-Unsubscribe-Post`. `EmailMessage` gained optional `ReplyTo` and `Headers`, passed through by both senders.
  - `UnsubscribeService`, `IUnsubscribeTokens` → Infrastructure `DataProtectionUnsubscribeTokens` (purpose
    `SilvanoCommerce.Unsubscribe.v1`, no expiry), and `IMarketingLinks` → Api `MarketingLinks`.
- API:
  - `/api/marketing-emails` (StoreOwner): list, get, `audience`, `test`, send.
  - `/api/unsubscribe` (public): GET describe and POST with `X-Store` (the token's store must match), plus
    `POST /api/unsubscribe/one-click?token=`, exempt from `X-Store` in `TenantResolutionMiddleware`.
- Frontend:
  - Owner-only `/admin/marketing` (list with progress), `/admin/marketing/new` (`?drop=` preselects; audience select
    with counts, test/send buttons via `intent`, confirm, values kept by `attempt` key), `/admin/marketing/[id]`.
  - "Emails" link on `/admin`, and "Email these buyers" on the drop page.
  - Public `/s/[store]/unsubscribe` (confirm button; `token=test` explains test copies; a bad token gets a friendly
    message).
- Bug caught by screenshots: the long unsubscribe token stretched the email sideways on phones; fixed with
  `footerLink` and `word-break` on linked addresses.
- Known: real volume needs a verified custom sending domain and an Azure quota increase (`infra/README.md`,
  "Marketing email"). There's no open/click tracking, bounce handling, scheduling or double opt-in. A crash
  mid-send can rarely double-send one copy.
- Local e2e gotcha: repeated runs use up the silvano store's Body Wave stock (`customer-account.spec.ts` then times
  out on a disabled "Add to cart"); restock it through `PUT /api/inventory/{variantId}`.
- Tests:
  - 17 unit (`Marketing/MarketingEmailTests`): audiences, validation, the daily limit, test send, dispatch sent /
    batch / skipped / backoff and failed / stuck release, unsubscribe incl. another store's token, and content
    encoding / links / drop button / footer.
  - 2 integration: `MarketingEmailTests`, the full flow through the real worker, incl. the one-click POST without
    `X-Store` and two concurrent rounds sending each copy once; and SMTP Reply-To + headers in `EmailDeliveryTests`.
  - Playwright `marketing-emails.spec.ts`.
  - Mutation-checked: dropping the consent re-check fails the Skipped test, and dropping the concurrency token makes
    the concurrent-rounds test send duplicates.
  - Totals: 351 unit + 78 integration + 14 e2e.

**Pre-tester G1 — stock concurrency, complete** (branch `feat/stock-concurrency`; ADR-019):
- `Inventory.Version` (`uint`, `IsRowVersion()`) maps to Postgres's `xmin`, so every stock save carries
  `WHERE xmin = <read>` and a save from a stale read throws `DbUpdateConcurrencyException`. Migration
  `InventoryConcurrency` adds no column (Npgsql skips `xmin`); it zeroes any negative row, then adds
  `CHECK ("Quantity" >= 0)` (`CK_Inventories_Quantity_NotNegative`).
- `OrderService.CreateOrderAsync` and `UpdateOrderStatusAsync` run through `WithStockRetryAsync`: on a clash,
  `IAppDbContext.ClearChangeTracker()` (new), a random 5 ms to 20 ms × attempt wait, and the whole operation again from a fresh read,
  up to `StockConflictException.MaxAttempts` (8). The retry wraps only up to the save, so a saved order is never
  created twice; payment checkout and emails run after it. A retried cancel re-reads the order, so two releases at
  once (cancelled page + unpaid-order job) give stock back once. `InventoryService.UpdateStockAsync` (admin, absolute
  set) does **not** retry: it answers 409 "changed while saving… Reload and try again."
- Planned as 3 attempts; raised to 8 with the random wait after reasoning about bursts (each clash has one winner,
  so 20 shoppers for 10 units needs several rounds). The burst integration test confirms no false sell-outs.
- New `Application/Inventories/StockConflictException` → **409** on `POST /api/orders`, `PUT /api/orders/{id}/status`,
  `PUT /api/inventory/{id}` and `POST /api/payments/orders/{id}/release`. Checkout messages: "Sorry, X (Black / M)
  just sold out." / "Sorry, only 2 of X (…) left." (was a 400 naming the SKU); reopening: "Can't reopen this order:
  X (…) has 0 left and the order needs 1."; exhausted retries: "Lots of people are ordering this right now…".
- Frontend: checkout already shows the API's message and keeps the cart. The admin stock form's action had no error
  handling (any API error was an error page); it now redirects to `/admin/inventory?error=…`, shown as an alert.
- Tests: 6 unit (`Orders/StockConflictTests`, a context that fails saves on purpose: messages, retry takes stock once,
  busy after 8 clashes saves nothing, retried cancel, admin set not retried) + 3 updated for the new type;
  6 integration (`StockConcurrencyTests`, requests released together against real Postgres: 10 orders for the last
  unit → 1 OK / 9 × 409 / stock 0 / 1 order line; 20 for 10 units → exactly 10 OK; an order losing one item takes no
  stock; two reopenings for 1 unit → one; an order released 4× at once → stock back once; DB refuses negative stock),
  stable over 6 runs; `OrderCreationTests` now expects 409. Playwright `stock-sold-out.spec.ts`.
  Mutation-checked (the `xmin` mapping kept, the concurrency check removed): the first four integration tests fail.
  For example, all 10 orders get the last unit. (The double-release test doesn't fail without it, because the
  overwrite hides the double give-back, as its comment says.) Totals: 357 unit + 84 integration + 15 e2e, all passing on a `--no-cache` rebuilt Docker
  stack.
- Known, unchanged: two orders with a **new** email at the same moment can collide on the customers' unique email
  index (500); the admin stock form saves the number shown when the page loaded (the 409 covers only a clash inside
  the save).

**Pre-tester G2 — delivery details, complete** (branch `feat/delivery-details`):
- Domain: `FulfilmentMethod { Collection, Delivery }` and `DeliveryAddress` (Line1, Line2?, Suburb, City, Province,
  PostalCode) in `Domain/Entities/Fulfilment.cs`; `Order` gains `FulfilmentMethod?` (null = placed before shoppers
  could choose), `DeliveryAddress?` (owned type: `DeliveryAddress_*` columns on Orders, no table) and
  `FulfilmentNote` (500). `StoreSettings` gains `OffersCollection` / `OffersDelivery` (both true, also for existing
  stores: the migration's defaults were edited to `true`) and `CollectionDetails` / `DeliveryDetails` (300).
  Migration `AddDeliveryDetails`. The unit tests' `TestDbContext` declares `OwnsOne` too (it doesn't load
  Infrastructure configurations; without it every InMemory test failed on "DeliveryAddress requires a key").
- Application: `Orders/OrderFulfilment.cs`: `FulfilmentRequest`, `DeliveryAddressDto`, `OrderFulfilmentDto`, and
  `FulfilmentRules.Resolve`:
  - Without a method, the order is for collection when the store offers it, else 400 "Choose how to get your order."
    This was option (a), chosen by the user, so the ~40 existing API callers and tests keep working.
  - A method the store doesn't offer gives a 400.
  - Delivery needs a full address: one of the 9 provinces (any case, stored canonically), a 4-digit postal code, and a
    400 naming the missing field.
  - Collection drops any address sent.
  - Texts are tidied.
  - It is checked before stock, so a bad address never reads as "sold out".
  - `CreateOrderRequest.Fulfilment` and `OrderDto.Fulfilment` are both optional and last.
  - `Settings/StoreFulfilmentSettings` is both the DTO part and the request: at least one method, texts tidied.
    `StoreSettingsService.UpdateFulfilmentAsync`.
  - `OrderEmails`: "Delivery to: …" plus "{store} will arrange delivery…" (shopper) / "You arrange this delivery: no
    delivery fee was added" (owner); collection shows the owner's collection details, else the contact address, else
    "will let you know where and when"; the note as "Your note:" / "Note from the shopper:". Totals are unchanged.
- API: `PUT /api/store-settings/fulfilment` (Owner; separate from the text, contact and homepage PUTs).
- Frontend:
  - `features/checkout/FulfilmentFields.tsx` on the cart's checkout form: Collect / Deliver to me radios, or one line
    of text when only one is offered.
  - Address fields: a province select and a 4-digit postal code. Copy: "No delivery fee is added to your order."
  - An optional note.
  - The cart reads `GET /api/store-settings` client-side for the offers and the contact address. The confirmation
    shows how the order arrives.
  - Admin order page: a "Deliver to" / "Collection" section with the note. The orders list shows a Deliver/Collect badge.
  - `StoreFulfilmentForm` under store settings ("Collection and delivery"), keeping values on a refused save.
  - The tester guide mentions delivery, and its "no delivery yet" limitation was reworded.
- Not done from the plan: the PayFast "complete" page doesn't show the method (it only has the order's payment
  status). The email and the admin order page do.
- Tests: 22 unit (`Orders/FulfilmentTests`: default to collection, refused without collection, address tidied and
  stored, each missing or invalid field, no address, collection ignores the address, methods not offered or unknown,
  note too long, settings default, save and keep the rest, at least one, length, emails for delivery, collection,
  and older orders, with the note encoded in HTML); 1 integration (`DeliveryDetailsTests`: public settings, delivery
  round trip on Postgres, owner-only settings with staff 403 and anonymous 401, both off 400, delivery refused once
  switched off with no stock taken, collection stores no address); Playwright `delivery.spec.ts`. Two locator fixes
  in specs: `getByRole("alert")` also matches Next's route announcer (use the text), and `stock-sold-out.spec.ts` now
  waits for the cart URL (the product page heading has the same name). Totals: 379 unit + 85 integration + 16 e2e,
  all passing on rebuilt images (3 clean full runs).
- Known: `storefront-videos.spec.ts` is intermittent. It failed in 2 of 5 full runs that weren't rate limited, passed
  when run on its own, and passed in the last two full runs. Its error wasn't captured; G2 doesn't touch videos. Back-to-back full e2e runs hit the dev signup limit (restart the API).
- Local gotcha: a background `docker compose build` was cut off when the session ended, leaving the API image 22 hours
  old. Check `docker image ls` ages and that a new endpoint answers 401, not 404, before running e2e.

**Pre-tester G3 — fulfilment status, complete** (branch `feat/fulfilment-status`):
- Decided with the user: (1a) the shopper's order status page opens with a key in the link, so guests can use it too;
  (2a) emails only for "ready for collection" and "shipped", not for delivered/collected.
- Domain: `FulfilmentStatus { Unfulfilled, ReadyForCollection, Shipped, Delivered }` (in `Fulfilment.cs`, separate from
  `OrderStatus` and `PaymentStatus`). `Order` gains `FulfilmentStatus` (stored as a string, default Unfulfilled),
  `TrackingNumber` (100), `TrackingUrl` (500) and `FulfilmentUpdatedAt`. Migration `AddFulfilmentStatus`, with the
  default edited to `'Unfulfilled'` for existing orders.
- Application:
  - `Orders/OrderTracking.cs`: the `IOrderStatusKeys` port, `UpdateFulfilmentRequest`, `ShopperOrderDto` and
    `FulfilmentStatusRules`.
  - Allowed steps: collection orders go Unfulfilled → ReadyForCollection → Delivered; delivery orders go Unfulfilled →
    Shipped → Delivered; orders with no method can use any step.
  - Refused: cancelled orders and those still awaiting payment.
  - Tracking is only accepted with Shipped (an https link with a host and no user info); other steps clear it.
  - `Label()`: Being prepared / Ready for collection / On its way / Collected or Delivered.
  - `OrderTrackingService`:
    - `UpdateFulfilmentAsync` queues an email only on a real change to ReadyForCollection or Shipped. Going back a step,
      or saving the same step, sends nothing.
    - `GetForShopperAsync(key)` returns null unless the key's store is the request's store.
    - `WithStatusKeys` adds keys to the account's orders.
  - `OrderNotificationService` gains `QueueFulfilmentUpdateAsync`, and its constructor gains `IOrderStatusKeys`.
  - `OrderEmails` adds `ReadyForCollection` (collection details or the address, plus the note) and `Shipped` (the
    tracking number, and the courier link made clickable with `linkify`).
  - The confirmation's button is now "Track your order", linking to the status page; the account page link is gone.
  - `IAccountLinks.OrderStatus(slug, orderId, key)` builds `/s/{slug}/orders/{id}?key=`.
  - `OrderDto` gains `FulfilmentStatus`, `TrackingNumber`, `TrackingUrl`, `FulfilmentUpdatedAt` and `StatusKey`
    (filled only for the customer's own orders).
- Infrastructure: `Orders/DataProtectionOrderStatusKeys` (purpose `SilvanoCommerce.OrderStatus.v1`, no expiry, the
  same pattern as unsubscribe tokens).
- API:
  - `PUT /api/orders/{id}/fulfilment` (StoreAdmin).
  - Public `GET /api/order-status?key=`: no email address, and `DeliveryArea` without the street line. Any bad key, or
    another store's key, gets a 404.
  - `/api/account/orders` now carries a `statusKey` on each order.
- Frontend:
  - Public `/s/[store]/orders/[id]?key=` (noindex): a heading, a three-step progress line (not shown when cancelled or
    awaiting payment), tracking, collection/delivery details with the note, and the items. An invalid key gets
    "This order link isn't valid".
  - Admin order page: a "Fulfilment" section with `FulfilmentStatusForm`. It offers only the steps for the order's
    method, shows tracking fields only for Shipped, notes "The shopper gets an email…", keeps typed values on a
    refused save, and is hidden for cancelled or unpaid orders. The orders list shows the step label.
  - The account page shows the step and a "Track this order" link.
  - `features/orders/fulfilment-label.ts` is a plain module, so server components can call it (a function exported
    from a `"use client"` file can't be).
  - The tester guide covers marking an order ready or shipped.
- Tests:
  - 16 unit (`Orders/FulfilmentStatusTests`): shipped with tracking and one email (with the link and key, and a
    clickable courier link); saving the same step again sends nothing; ready for collection says where; delivered or
    going back sends nothing and clears tracking; wrong steps and bad tracking are refused; cancelled and unpaid
    orders are refused; not found; the status page without the street, for its own store only; collected label; account
    keys. 2 existing assertions were updated (the confirmation link).
  - 2 integration (`FulfilmentTrackingTests`, with the real outbox worker and real Data Protection keys): permissions
    (anonymous 401, customer 403, staff OK), a wrong step 400, the email, the page without signing in and without the
    street, another store's key and an edited key both 404, delivered sends nothing more; the account orders' key
    opens the page. `OrderEmailTests` was updated for the new link.
  - Playwright `fulfilment.spec.ts`.
  - Mutation-checked: dropping the store check on the key fails the cross-store unit test.
  - Totals: 395 unit + 87 integration + 17 e2e, all passing on rebuilt images (first full run clean).
- Known: the PayFast "complete" page still doesn't link to the status page (the email does). The status page's dates
  are shown in South African time.

**Pre-tester G4 — phone + channel, complete** (branch `feat/phone-and-channel`):
- Decided with the user:
  - (1a) the latest `?ch=` tag seen before ordering wins;
  - (2a) sales per channel are shown in the AI assistant's summary and on the admin orders page;
  - (3a) the admin order shows a "Chat on WhatsApp" link;
  - the phone is **required** (the roadmap said optional), and the API enforces it, not just the form.
- Domain:
  - `Customer.Phone` holds the latest number and `Order.Phone` the number given with that order (a snapshot, so a later
    change doesn't rewrite old orders). Both are E.164, 16 characters.
  - New `SalesChannel { Web, WhatsApp, Instagram, TikTok, Other }`, and `Order.Channel` is stored as a string.
  - Migration `AddPhoneAndChannel`; its default was edited to `'Web'` for existing orders.
- Application:
  - `Orders/ContactAndChannel.cs`: `PhoneNumbers.Normalise` turns `082 123 4567`, `0821234567`, `27821234567`,
    `+27 82…` and `+27 082…` into `+27821234567`, and keeps a foreign number starting with `+` (8 to 15 digits).
    Anything else gives a 400 "Enter a phone number like 082 123 4567."; a missing phone gives its own 400.
    `PhoneNumbers.Display` shows `+27 82 123 4567`.
  - `SalesChannels.FromTag`: no tag means Web, a known tag (any case) maps to its channel, anything else is Other (an
    enum number counts as Other).
  - `CreateOrderRequest` gains a required positional `Phone`, fourth after `Items`, so the compiler flagged every
    caller. The 32 test call sites got `"082 123 4567"` from a scratchpad script. `Channel` was added as the last,
    optional field.
  - `OrderService` checks the phone before the address and stock, so a bad phone never reads as "sold out".
  - `OrderDto` gains `CustomerPhone` and `Channel`. `CustomerSummaryDto` and `CustomerProfileDto` gain `Phone` (so
    checkout fills it in for signed-in shoppers). The owner's new-order alert gains a "Phone: +27 82 …" line.
  - The phone isn't marketing data: it isn't in the marketing CSV, and consent stays email-only.
- Sales summary: `SalesSummaryDto` gains `OrdersByChannel` and `RevenueByChannel` (every channel, in enum order).
  `TotalRevenue` now also leaves out orders still waiting for payment, not only cancelled ones, to match customer
  spend. The plan wrongly said it already did. New `GET /api/orders/sales-summary` (StoreAdmin).
- Frontend:
  - `features/channel/channel.ts` keeps the tag in local storage per store (`silvano-channel-{store}`) and clears it
    once an order is placed.
  - `ChannelTracker` in the store layout (inside Suspense, since it uses `useSearchParams`) reads `?ch=` on any page.
  - Checkout has a required "Phone" input (type tel, "Only for the store to contact you about this order").
  - Admin order page: a phone `tel:` link, "Chat on WhatsApp" (`wa.me/27…`) and "From {channel}". The orders list
    shows a channel badge (not for Web) and a "Where orders come from" table (only channels with sales). The customers
    list and detail show the phone, with a WhatsApp link on the detail.
  - `ShareLinks` on the admin product page (active products only) and the drop page: "Share on WhatsApp"
    (`wa.me/?text=`), and "Copy link for Instagram", "for TikTok" and a plain link. The origin is read with
    `useSyncExternalStore`, since the lint rule refuses setState inside an effect.
  - `lib/phone.ts` has the display and WhatsApp helpers. The tester guide mentions share links.
- Tests:
  - 34 unit (`Orders/PhoneAndChannelTests`): accepted forms, refused forms, missing phone, display, tag mapping, the
    order keeps its phone while the customer keeps the latest, a refused phone takes no stock and creates no
    customer, the summary per channel leaves out cancelled and unpaid, and the owner's alert phone line.
  - 1 integration (`PhoneAndChannelTests`): missing and bad phone 400, phone and channel round trip, the summary
    staff-only (anonymous 401), and the customer list's latest phone.
  - Every e2e checkout now fills "Phone". `customer-account.spec.ts` asserts the signed-in prefill (`+27821234567`).
  - New `phone-and-channel.spec.ts`: the share link carries `?ch=whatsapp`; the shopper browses away and back; a bad
    phone is refused; the order shows WhatsApp, `+27 82 123 4567` and `wa.me/27821234567`; the channel table shows
    R320.00.
  - Totals: 429 unit + 88 integration + 18 e2e, all passing on rebuilt images (first full run clean).
- Known: the channel is whatever the browser reports, so it's attribution only. The shopper's account page has no way
  to change the phone except ordering again. Old customers and orders have no phone.

**Pre-tester G5 — AI listing assistant, complete** (branch `feat/ai-listing-assistant`; with it, all five
pre-tester gaps are done in code):
- Decided with the user:
  - (1a) the photo is resized in the browser (canvas, longest side 1000 px, JPEG 0.85), and the API refuses anything
    over 2 MB, so there's no server-side image library;
  - (2a) the suggested variants the owner keeps are created on save, at the product's price and 0 in stock;
  - (3a) a live check against real Claude.
- Application:
  - `Ai/ProductDraft.cs` holds `AiImage`, `ProductDraftRequest`, `ProductDraftDto`, `ProductDraftVariantDto` and
    `AiProductDraftUnavailableException`. `Ai/Prompts/ProductDraftPrompt.cs` grounds the draft in the store's active
    categories (id and name) and the attribute values its variants already use. The schema has no stock or SKU fields.
  - `IAiProvider` gains an image overload of `GenerateStructuredOutputAsync`. Its default implementation refuses an
    image, so the existing fakes keep compiling.
  - `ProductDraftService.DraftAsync` checks in code:
    - **Input:** notes and/or a photo; notes up to 2,000 characters; jpeg/png/webp; under 2 MB.
    - **Category:** only an active store category is kept. A made-up or inactive id is dropped with a warning. A
      suggested new name that `NearlySame` matches (case, spacing, plural, a Levenshtein distance of 2 or less for
      names of 5+ characters) becomes the existing category; otherwise it's returned as `SuggestedCategoryName`.
    - **Price:** kept only if `AmountsIn(notes)` finds that amount (R450, R 1 299.00, 1,299, 450,50), so a photo-only
      draft never has a price.
    - **Claims:** sentences with an `UnprovableClaims` term (100%, human hair, silk, leather, linen, "made in",
      authentic…) that the notes don't contain are removed, with a warning.
    - **Variants:** tidied, deduplicated, at most 20, at least one.
    - **SKUs:** name initials plus up to 3 letters of colour/texture plus size/length, unique against the store and
      the draft (with a -2 suffix on a clash).
    - **Failures:** any provider failure or broken reply raises `AiProductDraftUnavailableException`.
- Infrastructure: `AnthropicAiProvider` sends an `ImageBlockParam` (`Base64ImageSource`; note it's `MediaType.ImageWebP`
  with a capital P) ahead of the text, with 2048 max tokens for image calls.
- API:
  - `POST /api/ai/product-draft` (StoreAdmin, multipart `notes` + `image`, `[RequestSizeLimit(3_000_000)]`): 400 for
    bad input, 503 when unavailable.
  - New `AiEndpoint.ProductDraft`, limited per user to `RateLimiting:ProductDraftsPerHour` (20).
- Frontend:
  - `/admin/products/new` now uses `features/admin/NewProductForm.tsx`: a "Draft with AI" panel (notes, photo with a
    preview, warnings, a "Create it" button for the suggested category) above one controlled form that also works
    without the AI.
  - `features/admin/product-draft-actions.ts` holds the server actions (the admin token is an httpOnly cookie, so the
    browser can't call the API): draft; create the suggested category; save. Saving creates the product, then the
    kept variants, then uploads the same photo, and redirects to `/edit?created=1`. If a later step fails, it
    redirects to `?draftIssues=…`, which the edit page shows.
  - `lib/resize-image.ts` does the browser resize. The old `createProductAction` was removed (the edit page still
    uses `ProductForm`). The tester guide mentions "Draft with AI".
- Tests:
  - 24 unit (`Ai/ProductDraftServiceTests`, with a scripted provider): the grounding in the prompt (inactive
    categories left out), a made-up or inactive id dropped, near-duplicates, prices kept (5 formats) or removed, a
    photo-only draft with no price and the photo passed through byte for byte, a claim removed or kept, variant
    tidying and SKUs, a SKU clash suffix, 0 or 25 variants, input refused before any AI call, and a broken reply
    meaning unavailable.
  - Mutation-checked: dropping the price check fails 2 tests.
  - 1 integration (`ProductDraftTests`, faked AI, real multipart): anonymous 401, customer 403, a wrong type 400, the
    draft grounded in the store's category, the claim removed, nothing saved, and 429 over a limit of 2.
  - Playwright `ai-listing.spec.ts`: the plain form still saves; a notes draft against real Claude fills the form and
    saves with code SKUs, or shows "unavailable". Locator note: "Save" needs `exact: true`, because the photo label
    says "…when you save".
  - Totals: 453 unit + 89 integration + 20 e2e, all passing (clean full run).
- Live check with real Claude on the silvano store (hair categories):
  - Notes "Body wave bundle, 18 inch and 22 inch, natural black, R1500" → the Bundles category, R1500, two variants
    reusing the store's `18"` spelling, and no hair claims.
  - Linen wrap dress photo plus "Wrap dress, sizes S and M, R899" → R899 kept, no "linen" claim, and a "Clothing"
    suggestion, since no hair category fits.
  - The leather-jacket photo alone → "Dark Hardcover Notebook". The photo is centred on a book being held, so
    photo-only drafts describe the most prominent object; a line of notes fixes that. No price, no leather claim.
- Gotcha: one Docker `next build` failed fetching Google Fonts (`next/font/google`, "Module not found …
  internal/font/google/font"). It was a network blip; a plain retry worked. Always check the build log's exit code
  and the image ages, not just the background task's exit code.

**Pre-tester follow-up: own PayFast sandbox accounts only** (branch `feat/own-payfast-sandbox`):
- Found on staging: checkout with the one-click "Use PayFast's test merchant" failed at PayFast with "Generated
  signature does not match submitted signature". Reproduced from scratch: forms signed for the shared merchant
  `10000100`, with or without its published passphrase `jt7NOE43FZPn` (still in PayFast's docs), are all refused by the
  sandbox now. Forms from our own code for the user's own sandbox account are accepted (six awkward-name orders). So
  the shared account changed (anyone can edit it), and our signing is fine. The user then completed a real sandbox
  payment on staging, and the ITN arrived: B7's last open item.
- Removed: `POST /api/store-payments/payfast/test-merchant`, `PaymentSettingsService.UsePayFastTestMerchantAsync` and
  the `PayFastTestMerchant` credentials, and the admin button, action and API helper.
  `PaymentSettingsService.SharedTestMerchantId` stays: `SavePayFastAsync` refuses that ID with a pointer to
  sandbox.payfast.co.za, and `UsesTestMerchant` now drives a warning on `/admin/payments` for any store still connected
  to it.
- The payments page now gives 3 steps: sign up, set a Salt Passphrase, enter the ID, key and passphrase. The tester
  guide step and docs were updated (API, ADR-016 note, TESTING, infra/README, e2e README).
- Tests:
  - The unit kit has its own `PaymentTestKit.SandboxAccount` and `ConnectPayFastAsync()`. New unit tests: the shared
    ID is refused, and a still-connected store is flagged.
  - `PaymentFlowTests` connect through `PUT /api/store-payments/payfast` (staff 403 via the same call).
  - `PayFastGatewayTests` keep the published sample values as local signing fixtures.
  - `payments.spec.ts` checks there's no test-merchant button, the shared ID is refused in the form, then connects a
    made-up account (PayFast's page is stubbed).
  - Totals: 454 unit + 89 integration + 20 e2e.

**Fix: fonts ship with the app** (branch `fix/self-hosted-fonts`):
- `next/font/google` downloaded Inter and Fraunces from Google on every `next build`. That failed the Docker build
  twice in a row ("Module not found: Can't resolve '@vercel/turbopack-next/internal/font/google/font'"), and the same
  build runs in the deploy workflow.
- The fonts now come from npm: `@fontsource-variable/inter` and `@fontsource-variable/fraunces` (both `5.3.0`, exact,
  OFL). `app/layout.tsx` imports their `wght.css`. `globals.css` sets `--font-sans: "Inter Variable", …` and
  `--font-display: "Fraunces Variable", …` directly; the `next/font` class variables are gone.
- The fonts are still variable and still split by character set (unicode-range), so a page loads only what it uses
  (checked: just the Latin files of each). The only thing lost is next/font's automatic fallback size adjustment.
- Verified: a local `next build` has no Google URLs and bundles 10 woff2 files; the Docker build succeeds with no font
  fetch in its log; in a browser both fonts load (headings computed as Fraunces, body as Inter) and the homepage
  screenshot looks the same; all 20 e2e specs pass.

**Payments step 1: several gateways per store, PayFast + Yoco** (branch `feat/payment-gateways`; ADR-020):
- Decided with the user after comparing options (incl. Peach Payments vs Stitch, and a platform-held-money
  "marketplace" model, rejected: PASA TPPP, FICA, chargeback liability): each store connects its **own** gateway
  accounts, as many as it likes, and the shopper chooses at checkout, like Shopify/WooCommerce. Plan: step 1 this core
  + Yoco; step 2 manual EFT and pay on collection (owner marks paid); step 3 more adapters as testers ask.
- Domain: `StorePaymentConnection` (store-owned, unique (StoreId, Provider); `Settings` and `Secrets` jsonb string
  maps, each secret encrypted on its own; `WebhookId`) replaces `StorePaymentSettings`. `Order.PaymentCheckoutId`
  (indexed). Migration `PaymentConnections` copies PayFast rows across in plain SQL keeping the encrypted values (no
  decryption); `Down` copies PayFast rows back.
- Application: `IPaymentGateway` reworked (`DisplayName`, `CredentialFields`, `ConnectAsync`, `DisconnectAsync`,
  async `CreateCheckoutAsync` returning `post` or `redirect`, `Identify` → order id or checkout id, `VerifyAsync` over
  the raw body + headers). `PaymentGatewayRegistry`, `PaymentProviders` constants. `PaymentConnectionService` replaces
  `PaymentSettingsService` (get, methods, `ResolveProviderAsync`, connect/reconnect: tested at the gateway first, old
  webhook removed; disconnect one). `CreateOrderRequest.PaymentProvider` (optional last; left out = first; not
  connected = 400 before stock). A notification only matches orders of the same provider. If the gateway can't start
  the payment, the order is cancelled at once and `PaymentUnavailableException` → 503. `OrderDto.PaymentProvider`;
  the paid email says "Paid with {provider}". Not-completed is now checked before the amount (expired events carry none).
- Infrastructure: `PayFastGateway` moved onto the contract (its validation and the shared-merchant refusal moved in
  from the service). New `YocoGateway` (`Payments:Yoco:BaseUrl`, default `https://payments.yoco.com`): only `sk_test_`
  keys; connect registers a webhook (`POST /api/webhooks`) at `/api/payment-notifications/yoco`, storing its `whsec_`
  secret; checkouts in cents with `Idempotency-Key` = order id and our complete/cancelled pages; Standard Webhooks
  verification (3-minute tolerance, any `v1,` signature), `mode` must be test, minimum R2.00. Payload field names
  confirmed against a working open-source Yoco integration (custom metadata is echoed), still to confirm with a real
  test payment.
- API: `GET /api/payments/methods` (`/method` kept), `GET/PUT/DELETE /api/store-payments/{provider}` (flat field
  object body; 404 unknown gateway), the notifications route reads the raw body of any content type (64 KB cap).
  `Program.cs` registers each adapter as a typed HttpClient and as `IPaymentGateway`.
- Frontend: `/admin/payments` has one card per gateway with its form built from the API's fields
  (`GatewayConnectForm`; secrets never echoed back after a refused save), per-gateway "get your keys" guides, connect
  and disconnect per gateway. Checkout: `PaymentChoice` ("How would you like to pay?") when 2+, the chosen gateway is
  sent; `goToPayment` handles redirects. `PaymentBadge` names the gateway. Banner, tester guide and checkout-complete
  copy made gateway-neutral.
- Tests: unit `PaymentConnectionServiceTests`, `MultipleGatewaysTests` (two scripted gateways); integration
  `YocoGatewayTests` (signature computed independently in Node), `YocoPaymentFlowTests`, `PaymentConnectionsMigrationTests`,
  PayFast connect checks in `PayFastGatewayTests`; `payments.spec.ts` checks the Yoco card and that live keys are
  refused. Mutation-checked: Yoco's signature check (7 fail), the same-gateway rule (1), the amount check (1).
  Totals: 464 unit + 127 integration + 20 e2e, all passing on rebuilt images.
- Bug caught by the e2e run: each field's help text sat inside its `<label>`, so "Merchant key"'s accessible name
  contained "merchant ID". Help is now outside the label, linked with `aria-describedby`.
- Verified on the local Docker stack: the migration moved all 41 existing local PayFast connections (merchant id +
  encrypted key). By hand, with a stand-in Yoco row inserted into a test store's database (then removed): both
  cards on the admin page, "How would you like to pay?" at checkout, "Pay with Yoco", and a keyless Yoco giving
  "We couldn't start the payment…" with the cart kept; mobile without sideways scroll.
- Known: the Yoco webhook needs a public HTTPS URL, so the real round trip is for staging (the user needs Yoco test
  keys); the two-gateway checkout choice has no e2e spec (connecting Yoco needs Yoco itself). Docker gotcha: on a slow
  connection `--no-cache` re-downloads base images (a 197 MB layer at ~76 KB/s); a plain `docker compose build`
  reuses them and still rebuilds changed layers; check image ages and that a new endpoint answers.

**Cart and checkout hardening + layout** (branch `feat/harden-cart-checkout`; from an `/impeccable critique` of the cart,
score 21/40; snapshot in `.impeccable/critique/`):
- Quantity: `features/cart/QuantityStepper.tsx` (− / number / +, 44px, labelled per product). Typing is a draft saved
  on blur/Enter; an empty or invalid box reverts. `CartContext.updateQuantity` clamps to at least 1 and never removes a
  line (clearing the box used to delete it: `Number("")` → 0 → remove). Only "Remove" removes.
- Checkout options: store settings and payment methods load together; until both arrive the form shows "Loading
  delivery and payment options..." and no order button, and a failure shows "Try again" (it used to fall back to a
  test-order store silently, and a PayFast store briefly showed "Place test order"). Submits are refused until ready.
- Order errors (`checkoutErrorMessage`): the API's plain-text message when it sends one; JSON validation bodies, 429,
  5xx and network failures get their own sentences, all saying the cart is saved. Shown as an alert above the button.
- Layout: each line is name + Remove, then stepper + line total (one row from `sm`); "Total (N items)" under the list;
  on phones the action sits in a sticky bottom bar (`ActionBar`), static from `sm`. Buttons carry the amount:
  "Checkout · R2 396.00", "Pay with PayFast · R899.00", "Place test order · R2 396.00" (specs match by substring).
  `lib/money.ts` `formatRand` ("R1 499.00", non-breaking thousands space; hand-rolled, since Intl en-ZA differs
  between Node and browsers), used on the cart page only so far. Checkout inputs are 16px on phones (no iOS zoom).
- One beta line at checkout, next to the button ("Beta · You'll pay on PayFast's test (sandbox) page, so no real money
  moves." / "Beta · This is a test order, so no payment is taken."), replacing the amber box.
- `BetaBanner` moved out of the root layout: the full amber banner is in the `(platform)` layout, and store pages
  (storefront and admin) render `<BetaBanner compact />`, one neutral line (30px on a phone instead of 70px). Pages
  outside both (e.g. the root 404) have no banner. `BETA_BANNER=off` still hides both.
- Tests: `cart.spec.ts` covers clearing the box, typing, reverting and −. All 20 e2e specs pass on a rebuilt image.

Azure production bootstrap remains **deliberately paused** (by the user's own choice, not a gap) —
see `infra/README.md`.

Branching: this work (and Slices 1–8's) lives on a `feat/*` branch off `develop` (e.g. `feat/ai-product-search`), merged via PR — never committed straight to `develop`. Also: never commit anything in this repo without being explicitly asked to, even at the end of a completed slice.
