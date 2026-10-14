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

Verification note: same browser-click-testing limitation as Slices 4/5/6's forms — no browser tool available this session. What's directly verified: every backend endpoint via curl (CRUD, auth gating, the includeInactive visibility rules), `tsc`/`next build` clean, and all four new/changed admin routes correctly redirecting unauthenticated visitors via `proxy.ts`. The forms' actual click-through (fill in a product, submit, see it in the list; add/edit/deactivate a variant) hasn't been manually confirmed yet — same category of gap as the login form was before the user tested it directly.

Not yet started: everything from **Slice 8 (Admin Inventory + Orders)** onward.

Branching: this work (and Slices 1–6's) lives on a `feat/*` branch off `develop` (e.g. `feat/admin-product-management`), merged via PR — never committed straight to `develop`. Also: never commit anything in this repo without being explicitly asked to, even at the end of a completed slice.
