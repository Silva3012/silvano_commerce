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

Note: mutation endpoints are intentionally unauthenticated for now — the SRS says "administrative mutations require authentication," but auth is explicitly Slice 6. Revisit once that slice lands.

**Slice 2 (Product Variants + Inventory) is complete end-to-end:**
- Domain: `ProductVariant` (ProductId, Sku, Length, Colour, Texture, Price, IsActive), `Inventory` (ProductVariantId, Quantity, UpdatedAt); `Product.Variants` nav collection ✅
- Persistence: `ProductVariantConfiguration` (unique `Sku` index, per SRS §23 "unique product SKUs"), `InventoryConfiguration` (unique `ProductVariantId` index enforcing the 1:1), EF Core migration `AddProductVariantsAndInventory`, dev seeding (multiple variants per product, including one zero-stock and one low-stock variant for demo purposes) ✅
- Application: `ProductVariantDto`, `ProductDetailDto`; `ProductService.GetProductByIdAsync` now returns `ProductDetailDto` with nested active variants + resolved stock quantity ✅
- API: variant/stock data is nested inside `GET /api/products/{id}` rather than exposed via separate `/api/variants`/`/api/inventory` endpoints — `docs/SRS.md` §9 defines no such endpoints, and the PRD structures "Product Variations" as a Product *Details* concern, not a catalogue-listing one, so `GET /api/products` (the list) is unchanged ✅
- Frontend: product detail page renders a client-side `VariantSelector` (`features/products/VariantSelector.tsx`) showing per-variant price and stock state (in stock / low stock / out of stock) ✅
- Testing: 2 new `ProductServiceTests` covering active-variant filtering + stock resolution (including the no-inventory-row fallback to 0) — 19 tests total, all passing ✅

Scope notes: no admin CRUD for variants/inventory yet (that's Slice 7/8); catalogue is still the original 5 seeded products, not yet expanded to the 10–20 the SRS targets for richer demo data (§24) — that's a seed-data task, not an entity/API gap, and can be picked up whenever.

Not yet started: everything from **Slice 3 (Customer Product Browsing)** onward. The frontend homepage (`/`) is also still the unmodified `create-next-app` boilerplate — that's explicitly Slice 3 scope.

Branching: this work (and Slice 1's) lives on a `feat/*` branch off `develop` (e.g. `feat/product-variants-inventory`), merged via PR — never committed straight to `develop`.
