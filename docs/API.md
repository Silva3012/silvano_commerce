# API Reference

Grounded in the real controllers (`backend/SilvanoCommerce.Api/Controllers/`). For interactive
exploration with live request/response schemas, run the API in `Development` and open
`/swagger` (wired up via `app.MapOpenApi()`/`UseSwaggerUI()` in `Program.cs`) — this document is
the quick-reference list, not a schema dump.

**Storefront visibility:** a product appears in any public response (list, detail, search,
recommendations) and can be ordered only if the product **and** its category are both active.
Deactivating a category hides its products without changing their own status, so reactivating the
category brings back exactly the ones that were showing before. A product can't be reactivated
while its category is inactive (`400`).

**Stores (multi-tenancy):** every endpoint except `/api/stores` belongs to one store and requires
an `X-Store: {slug}` header (missing → `400`, unknown or inactive store → `404`). Each request only
sees and changes its own store's data. A signed-in token is issued for one store (`store_id`
claim), and using it with a different store's `X-Store` returns `403`. See
[ADR-011](./decisions/ADR-011-multi-tenancy-shared-database.md).

**Auth convention:** endpoints with no note are public. `Admin` means
`[Authorize(Policy = "Admin")]` — a valid JWT bearer token with the `Admin` role, obtained from
`POST /api/auth/login`.

## Stores — `/api/stores`

| Method | Route | Auth | Purpose |
|---|---|---|---|
| GET | `/api/stores/{slug}` | — | `{slug, name}` of an active store; `404` otherwise. No `X-Store` header needed |

## Auth — `/api/auth`

| Method | Route | Auth | Purpose |
|---|---|---|---|
| POST | `/api/auth/login` | — | `{email, password}` → `{accessToken, expiresAt, email, role}`; signs in to the `X-Store` store only |
| GET | `/api/auth/me` | Admin | Verify a token is still valid |

## Products — `/api/products`

| Method | Route | Auth | Purpose |
|---|---|---|---|
| GET | `/api/products` | — | List, with `category`/`colour`/`texture`/`minLength`/`maxLength`/`maxPrice` filters; `includeInactive` honored only for Admin callers |
| GET | `/api/products/{id}` | — | Detail, including active variants + resolved stock; `404` if the product isn't visible on the storefront; `includeInactive` for Admin callers |
| POST | `/api/products` | Admin | Create |
| PUT | `/api/products/{id}` | Admin | Update |
| DELETE | `/api/products/{id}` | Admin | Deactivate (soft delete — no hard deletes anywhere in this API) |
| POST | `/api/products/{id}/reactivate` | Admin | Reactivate a deactivated product; `400` if its category is inactive |
| POST | `/api/products/{id}/image` | Admin | Upload a product image (multipart, `image/jpeg`\|`png`\|`webp`, max 5 MB) |
| DELETE | `/api/products/{id}/image` | Admin | Remove the product's image |

## Product Variants — `/api/products/{productId}/variants`

All endpoints Admin-only.

| Method | Route | Purpose |
|---|---|---|
| POST | `/api/products/{productId}/variants` | Create a variant (also creates its zero-stock `Inventory` row) |
| PUT | `/api/products/{productId}/variants/{variantId}` | Update |
| DELETE | `/api/products/{productId}/variants/{variantId}` | Deactivate |
| POST | `/api/products/{productId}/variants/{variantId}/reactivate` | Reactivate a deactivated variant |

## Categories — `/api/categories`

| Method | Route | Auth | Purpose |
|---|---|---|---|
| GET | `/api/categories` | — | List; `includeInactive` for Admin callers |
| POST | `/api/categories` | Admin | Create |
| PUT | `/api/categories/{id}` | Admin | Update |
| DELETE | `/api/categories/{id}` | Admin | Deactivate |
| POST | `/api/categories/{id}/reactivate` | Admin | Reactivate a deactivated category |

## Inventory — `/api/inventory`

All endpoints Admin-only.

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/inventory` | List stock levels; `lowStockOnly` filters to 5 or fewer units |
| PUT | `/api/inventory/{productVariantId}` | Set an **absolute** stock quantity (not a delta) |

## Orders — `/api/orders`

| Method | Route | Auth | Purpose |
|---|---|---|---|
| POST | `/api/orders` | — | Place an order (`{customerName, customerEmail, items: [{productVariantId, quantity}]}` — no price field; the backend always computes totals from the variant's current price) |
| GET | `/api/orders` | Admin | List, newest first |
| GET | `/api/orders/{id}` | Admin | Detail |
| PUT | `/api/orders/{id}/status` | Admin | Transition status (`Pending`/`Confirmed`/`Completed`/`Cancelled`) — cancelling restores stock, un-cancelling re-decrements it (rejected if no longer sufficient) |

## Store settings — `/api/store-settings`

| Method | Route | Auth | Purpose |
|---|---|---|---|
| GET | `/api/store-settings` | — | Storefront branding/copy (store name, homepage hero text, search placeholder, AI business description). Returns business-agnostic defaults if nothing has been configured yet |
| PUT | `/api/store-settings` | Admin | Update all settings (every field required) |

## AI — `/api/ai`

| Method | Route | Auth | Purpose |
|---|---|---|---|
| POST | `/api/ai/product-search` | — | `{query: "<free text>"}` → interpreted criteria + matching products (never a direct DB query from the model's output — see [AI architecture](./AI_ARCHITECTURE.md)) |
| POST | `/api/ai/recommendations` | — | `{productId}` → up to 3 recommended products, every ID validated against the real catalogue before being returned |
| POST | `/api/ai/admin-assistant` | Admin | `{question: "<free text>"}` → answer + which read-only tools were called, for transparency |

All three AI endpoints return `503` (with a safe, generic message — the real error is logged
server-side only) if the AI provider is unreachable or misconfigured; every other part of the API
is unaffected.
