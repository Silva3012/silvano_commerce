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

**Stores (multi-tenancy):** every endpoint except `/api/stores` and `/api/payment-notifications` belongs to one store and requires
an `X-Store: {slug}` header (missing → `400`, unknown or inactive store → `404`). Each request only
sees and changes its own store's data. A signed-in token is issued for one store (`store_id`
claim), and using it with a different store's `X-Store` returns `403`. See
[ADR-011](./decisions/ADR-011-multi-tenancy-shared-database.md).

**Auth convention:** endpoints with no note are public. Tokens come from `POST /api/auth/login`
(or from verifying a new store / accepting an invite) and belong to one store.
- `Admin` means the `StoreAdmin` policy: the store's **Owner or Staff**.
- `Owner` means the `StoreOwner` policy: the store's **Owner** only (store settings, team).
- `Customer` means the `Customer` policy: a signed-in **shopper** (`/api/account`). Customer tokens
  never satisfy `Admin` or `Owner`, and staff tokens never satisfy `Customer`.

A signed-in request is also rejected (`401`) once its user no longer exists in the store, so
removing a staff member ends their access immediately rather than when their token expires.

**Rate limits** (`429` beyond them; each is configurable under `RateLimiting:*`):

| Endpoints | Limit | Setting |
|---|---|---|
| Email-sending: `POST /api/stores`, `/api/auth/forgot-password`, `/api/account/register`, `/api/account/forgot-password` | 5 per client IP per 15 min | `EmailSendingPerWindow` |
| `POST /api/ai/product-search` | 10 per client IP per minute, **and** 200 per store per hour | `AiSearchPerMinute`, `AiSearchPerStorePerHour` |
| `POST /api/ai/recommendations` | 30 per client IP per minute (results cached per product for 1 hour, so a store makes at most one AI call per product per hour) | `RecommendationsPerMinute` |
| `POST /api/ai/admin-assistant` | 30 per signed-in user per hour | `AdminAssistantPerHour` |
| `POST /api/ai/product-draft` | 20 per signed-in user per hour | `ProductDraftsPerHour` |

"Client IP" is the shopper's, not the frontend server's: server-side storefront calls send it in
`X-Client-IP` with `X-Frontend-Key`, and the API only believes it when the key matches
(`Frontend:ProxyKey`). See [ADR-015](./decisions/ADR-015-trusted-client-ip.md).

## Stores — `/api/stores`

| Method | Route | Auth | Purpose |
|---|---|---|---|
| GET | `/api/stores/{slug}` | — | `{slug, name}` of an active store; `404` otherwise |
| GET | `/api/stores/slug-availability/{slug}` | — | `{available, reason}`: whether a store address is free and well-formed |
| POST | `/api/stores` | — | Self-service signup `{storeName, slug, email, password}` → `202 {slug}`. Creates the store (PendingVerification, so its storefront 404s), its owner and its settings, and emails a verification link. `400` for a taken/invalid address or short password; `503` if the email can't be sent (nothing is kept) |
| POST | `/api/stores/resend-verification` | — | `{slug, email}`: emails a new confirmation link (which replaces the old one, valid 24h) if the store is still unconfirmed and the email is its owner's. Always `202`, so it can't reveal who owns which store; `503` if the email can't be sent. Rate-limited like signup |
| POST | `/api/stores/verify` | — | `{token}` from the emailed link → `{slug, login}`: opens the store and signs the owner in. `400` if the link is invalid, expired or used |

None of these need an `X-Store` header: they're platform-level, not any one store's.

## Auth — `/api/auth`

| Method | Route | Auth | Purpose |
|---|---|---|---|
| POST | `/api/auth/login` | — | `{email, password}` → `{accessToken, expiresAt, email, role}`; signs in to the `X-Store` store only |
| GET | `/api/auth/me` | Admin | Verify a token is still valid; returns `{email, role}` (`Owner` or `Staff`) |
| POST | `/api/auth/forgot-password` | — | `{email}` → always `202`; emails a reset link (valid 1 hour) only if the address is someone in this store |
| POST | `/api/auth/reset-password` | — | `{token, password}` → `204`; `400` for a bad/expired/used link or one from another store |
| POST | `/api/auth/accept-invite` | — | `{token, password}` → login: sets an invited staff member's password and signs them in |

## Customer accounts — `/api/account`

Optional shopper accounts, one per store. Guest checkout is unchanged: an order creates or reuses a
customer by email, and an account is that same customer with a password, so orders placed as a
guest appear in the account. A password can only be set through an emailed link, so order history
is only ever opened by whoever controls the email address.

| Method | Route | Auth | Purpose |
|---|---|---|---|
| POST | `/api/account/register` | — | `{name, email}` → always `202`. Emails a link to choose a password (valid 24 hours), or, if the address already has an account, a sign-in reminder with a reset link. The response never reveals which |
| POST | `/api/account/set-password` | — | `{token, password}` from the emailed link → login (role `Customer`); `400` for a bad/expired/used link |
| POST | `/api/account/login` | — | `{email, password}` → login; `401` for a wrong password, an unknown email, or a guest with no password |
| POST | `/api/account/forgot-password` | — | `{email}` → always `202`; emails a reset link (valid 1 hour) to account holders only |
| POST | `/api/account/reset-password` | — | `{token, password}` → `204`; `400` for a bad link |
| GET | `/api/account/me` | Customer | `{name, email, marketingConsent}` |
| PUT | `/api/account/marketing-consent` | Customer | `{consent}` → `204`. Subscribe to or unsubscribe from the store's news and offers; unsubscribing records when |
| GET | `/api/account/orders` | Customer | The shopper's own orders, newest first, including any placed as a guest with the same email. Each carries `statusKey`, the key for that order's status page |

## Drops — `/api/drops`

A drop groups products sold together, with an optional date and place: an event and its tickets, a launch, a
collection. A product is in at most one drop. Its buyers are everyone with a completed order (not cancelled, not
awaiting payment) that includes one of its products.

| Method | Route | Auth | Purpose |
|---|---|---|---|
| GET | `/api/drops` | — | For shoppers: only drops with at least one product on sale (product and category active), upcoming soonest first, then undated by name, then past most recent first; `{id, name, description, startsAt, location, productCount, imageUrl}` where `productCount` counts products on sale and `imageUrl` is the photo of the cheapest one that has a photo. With `includeInactive=true` a store admin gets every drop (empty ones too), most recent date first, `productCount` counting all products and `imageUrl` null |
| GET | `/api/drops/{id}` | — | `{drop, products}`: only products visible on the storefront; `includeInactive` for store admins; `404` if not this store's |
| POST | `/api/drops` | StoreAdmin | `{name, description, startsAt, location}` → `201`. `startsAt` is UTC (a time without a zone is taken as UTC); blank optional fields become null; `400` without a name |
| PUT | `/api/drops/{id}` | StoreAdmin | Same body; replaces the details |
| PUT | `/api/drops/{id}/products` | StoreAdmin | `{productIds}` → `204`: exactly these become the drop's products; one in another drop moves here; `400` if an id isn't one of the store's products |
| DELETE | `/api/drops/{id}` | StoreAdmin | Real delete → `204`. Its products and orders stay, no longer grouped |
| GET | `/api/drops/{id}/buyers` | StoreAdmin | `{customerId, name, email, orderCount, spent, lastOrderAt, marketingConsentAt}`; `spent` counts only the drop's products |
| GET | `/api/drops/{id}/buyers/marketing-list` | StoreOwner | The same CSV as the store's marketing list, limited to the drop's buyers who agreed |

## Marketing emails — `/api/marketing-emails`

The owner's emails to customers who agreed to news and offers (ADR-018). Recipients are fixed when an email is sent
and a background worker sends to them gradually; each copy has its reader's own unsubscribe link. All routes are
**StoreOwner**.

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/marketing-emails` | Newest first: `{id, subject, body, audience, dropId, dropName, createdAt, total, sent, waiting, skipped, failed}`. `audience` is `AllSubscribers` or `DropBuyers`; `waiting` includes copies being sent now; `skipped` are people who unsubscribed before their copy went |
| GET | `/api/marketing-emails/{id}` | One email; `404` if not this store's |
| GET | `/api/marketing-emails/audience?audience=&dropId=` | `{count, remainingToday}`: how many people the audience reaches now, and how many more the store can email in the next 24 hours |
| POST | `/api/marketing-emails/test` | `{audience, dropId, subject, body}` → `204`: one copy to the signed-in owner now, subject prefixed `[Test]`; nothing recorded. `503` if the email provider refuses |
| POST | `/api/marketing-emails` | Same body → `201` with the email. `400` for a blank or too long subject (150) or body (5000), an unknown audience or drop, nobody in the audience, or going over the daily limit (`Marketing:MaxRecipientsPerStorePerDay`, default 200) |

## Order status — `/api/order-status`

The shopper's order status page, linked from every order email ("Track your order") and the account page. No sign-in:
the key in the link names the order and is sealed with Data Protection (purpose `SilvanoCommerce.OrderStatus.v1`, no
expiry).

| Method | Path | Auth | Description |
|---|---|---|---|
| GET | `/api/order-status?key=` | — | `{id, customerFirstName, createdAt, status, paymentStatus, fulfilmentMethod, fulfilmentStatus, fulfilmentLabel, fulfilmentUpdatedAt, trackingNumber, trackingUrl, deliveryArea, note, totalAmount, items}`. No email address, and `deliveryArea` leaves out the street line, since the link can be forwarded. `404` for a broken or edited key, or a key for another store than `X-Store` |

## Unsubscribe — `/api/unsubscribe`

Public; the token in each marketing email names the store and the customer.

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/unsubscribe?token=` | `{storeName, maskedEmail, subscribed}` for the confirm page; `404` for a token that isn't valid for this store |
| POST | `/api/unsubscribe` | `{token}` → `204`: withdraws the customer's marketing consent (fine to repeat); `404` as above |
| POST | `/api/unsubscribe/one-click?token=` | RFC 8058 one-click target from the `List-Unsubscribe` header → `200`. **No `X-Store` needed** (exempt in the tenant middleware): the token names the store |

## Customers — `/api/customers`

Everyone who has ordered from or registered with the store, guests included. Viewing is for owner and staff; the
marketing list download is owner only.

| Method | Route | Auth | Purpose |
|---|---|---|---|
| GET | `/api/customers?search=&marketingConsentOnly=` | StoreAdmin | `{id, name, email, phone, hasAccount, orderCount, totalSpent, lastOrderAt, createdAt, marketingConsentAt, marketingConsentWithdrawnAt}`, most recent order first. `search` matches name or email; `totalSpent` excludes cancelled and unpaid orders |
| GET | `/api/customers/{id}` | StoreAdmin | `{customer, orders}`; `404` if not in this store |
| GET | `/api/customers/marketing-list` | StoreOwner | CSV (`Name,Email,Consent given (UTC)`) of customers who currently agree to marketing. Cells starting with `=`, `+`, `-` or `@` are prefixed with `'` so spreadsheets don't run them |

## Team — `/api/team`

All endpoints Owner-only.

| Method | Route | Auth | Purpose |
|---|---|---|---|
| GET | `/api/team` | Owner | Members `{id, email, role, status, createdAt}`; `status` is `Invited` until they accept |
| POST | `/api/team/invites` | Owner | `{email}` → invite as Staff and email a link (valid 7 days). Re-inviting a pending address sends a fresh link; `400` if they're already a member; `503` if the email fails (the invite is kept, so it can be resent) |
| DELETE | `/api/team/{userId}` | Owner | Remove staff or cancel a pending invite; `400` for the owner |

## Products — `/api/products`

| Method | Route | Auth | Purpose |
|---|---|---|---|
| GET | `/api/products` | — | List, with `category`/`colour`/`texture`/`size`/`minLength`/`maxLength`/`maxPrice`/`drop` (a drop id) filters (variant filters must all match the same variant); each product carries its `dropId`; `includeInactive` honored only for Admin callers |
| GET | `/api/products/{id}` | — | Detail, including active variants + resolved stock, and `drop: {id, name, startsAt, location}` when it's part of one; `404` if the product isn't visible on the storefront; `includeInactive` for Admin callers |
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
| PUT | `/api/inventory/{productVariantId}` | Set an **absolute** stock quantity (not a delta). `409` if an order changed this stock while saving (not retried, since writing the number again would undo that order): reload and try again |

## Orders — `/api/orders`

| Method | Route | Auth | Purpose |
|---|---|---|---|
| POST | `/api/orders` | — | Place an order (`{customerName, customerEmail, items: [{productVariantId, quantity}], marketingConsent}` — no price field; `marketingConsent` is optional and defaults to `false`; `true` records the customer's agreement to marketing (an unticked box never removes earlier consent); the backend always computes totals from the variant's current price). If the store has PayFast connected, the order is saved with `paymentStatus: "AwaitingPayment"` (stock reserved) and the response carries `payment: {provider, actionUrl, fields}`, a signed form for the browser to POST to PayFast's sandbox; its emails wait until PayFast confirms payment. Otherwise (`paymentStatus: "NotRequired"`), a confirmation email to the shopper and a new-order alert to each store owner are queued straight away. Either way, emails are sent in the background and never delay or fail the order. Not enough stock → `409` with a message for the shopper (`Sorry, X (Black / M) just sold out.` or `Sorry, only 2 of X (…) left.`); this also covers losing a race for the last unit, and nothing is saved. Under heavy contention for one item, `409` `Lots of people are ordering this right now. Please try again.` Optional `fulfilment: {method, address, note}`: `method` is `Collection` or `Delivery` (one the store offers, else `400`); delivery needs `address: {line1, line2?, suburb, city, province, postalCode}` (one of the 9 provinces, a 4-digit postal code; `400` naming the missing field), collection ignores any address, and `note` (up to 500 characters) is for both. Without `fulfilment` the order is for collection if the store offers it, else `400` `Choose how to get your order.` The store arranges delivery itself: nothing is added to the total. Orders carry `fulfilment: {method, address, note}` (null for orders from before shoppers could choose) **`phone` is required**: any common way of writing a South African number (`082 123 4567`, `27821234567`, `+27 82 …`) or another country's starting with `+` (8–15 digits); stored as `+27821234567` on the order and as the customer's latest number, else `400` (`Enter a phone number like 082 123 4567.`). It's for contacting the shopper about the order, not for marketing. Optional `channel`: the `?ch=` tag of the link the shopper followed (`whatsapp`, `instagram`, `tiktok`; anything else is `Other`, none is `Web`). Orders carry `customerPhone` and `channel` |
| GET | `/api/orders` | Admin | List, newest first |
| GET | `/api/orders/sales-summary` | StoreAdmin | `{totalOrders, totalRevenue, ordersByStatus, ordersByChannel, revenueByChannel}`. Revenue and the per-channel figures leave out cancelled orders and those still waiting for payment; every channel appears, in the order Web, WhatsApp, Instagram, TikTok, Other. Also what the AI assistant's `get_sales_summary` tool returns |
| GET | `/api/orders/{id}` | Admin | Detail |
| PUT | `/api/orders/{id}/status` | Admin | Transition status (`Pending`/`Confirmed`/`Completed`/`Cancelled`) — cancelling restores stock (once, even if two releases race), un-cancelling re-decrements it (`409` if no longer sufficient) |
| PUT | `/api/orders/{id}/fulfilment` | StoreAdmin | `{status, trackingNumber?, trackingUrl?}`: move the order on. `status` is `Unfulfilled`, `ReadyForCollection` (collection orders), `Shipped` (delivery orders) or `Delivered`; orders from before shoppers chose a method can use any. Tracking only with `Shipped` (link must be `https://`); other steps clear it. `400` for a step that doesn't fit, a cancelled order, or one still awaiting payment. Changing to `ReadyForCollection` or `Shipped` queues an email to the shopper with a "Track your order" link; going back or saving the same step sends nothing. Orders carry `fulfilmentStatus`, `trackingNumber`, `trackingUrl`, `fulfilmentUpdatedAt` |

## Payments — `/api/payments`, `/api/store-payments`, `/api/payment-notifications`

Beta: test mode only. PayFast runs in its sandbox (the API refuses to start with a non-sandbox PayFast URL) and Yoco
accepts only test keys (`sk_test_…`; live keys and live-mode webhooks are refused). Each store connects its own
accounts, as many gateways as it likes, and money never passes through the platform. See
[ADR-016](./decisions/ADR-016-store-payment-gateways.md) and [ADR-020](./decisions/ADR-020-multiple-payment-gateways.md).

| Method | Route | Auth | Purpose |
|---|---|---|---|
| GET | `/api/payments/methods` | — | `[{provider, displayName}]`: the ways shoppers can pay, in the order connected; empty when the store takes test orders without payment. `POST /api/orders` takes the chosen `paymentProvider` (optional; left out = the first; one the store hasn't connected = `400`) |
| GET | `/api/payments/method` | — | Older: `{provider}` of the first gateway, or `null` |
| GET | `/api/payments/orders/{id}` | — | `{orderId, paymentStatus, status}` for the page the shopper returns to; `404` if it isn't this store's order |
| POST | `/api/payments/orders/{id}/release` | — | The shopper cancelled on the gateway's page: cancels the order if it's still awaiting payment, returning its stock → `204` (a no-op for paid or test orders, or one already released). `409` only if its stock stayed busy through every retry; the unpaid-order job releases it later anyway |
| GET | `/api/store-payments` | Owner | `{connected, connections, gateways}`. `connections`: `[{provider, displayName, settings, secretsSet, usesTestMerchant, updatedAt}]`, only non-secret settings (PayFast's `merchantId`, Yoco's `keyEnding`), never keys, passphrases or webhook secrets. `gateways`: every gateway the store can connect, with its form `fields` (`name, label, secret, required, help`). `usesTestMerchant` flags a store still on PayFast's shared test merchant (`10000100`), which no longer works |
| PUT | `/api/store-payments/{provider}` | Owner | Connect or reconnect one gateway; the body is its fields as a flat object. PayFast: `{merchantId, merchantKey, passphrase?}` (refuses `10000100`). Yoco: `{secretKey}` (`sk_test_…`; registers a webhook at Yoco, which also tests the key). Secrets are stored encrypted. `400` with a message for the owner when values are wrong or the gateway refuses them (the old connection stays); `404` for an unknown gateway |
| DELETE | `/api/store-payments/{provider}` | Owner | Disconnect one gateway (deletes Yoco's webhook) → `204`. With none left, orders become test orders again |
| POST | `/api/payment-notifications/payfast` | — (no `X-Store`) | PayFast's ITN, form-encoded. The store comes from the order it names. It's verified with that store's credentials (signature, merchant, PayFast's `/eng/query/validate`, amount = order total) before the order is marked `Paid` |
| POST | `/api/payment-notifications/yoco` | — (no `X-Store`) | Yoco's webhook, JSON, signed the Standard Webhooks way (`webhook-id`, `webhook-timestamp` within 3 minutes, `webhook-signature`). The order is found by Yoco's checkout id (`payload.metadata.checkoutId`) and verified with that store's webhook secret; `payment.succeeded` with the order's amount marks it `Paid`; other events change nothing. Events for checkouts that aren't ours are ignored |

For both notification routes: `200` once handled, including rejected notifications (logged), and a notification can
only pay an order placed through that same gateway; `500` if the database (or PayFast's validate call) can't be
reached, so the gateway retries. If a gateway can't start a payment, `POST /api/orders` answers `503` with a message
and the order is released at once (stock back).

Orders never paid are cancelled (stock returned) after `Payments:UnpaidOrderMinutes` (default 60). Order DTOs carry
`paymentStatus` (`NotRequired`/`AwaitingPayment`/`Paid`) and `paidAt`, separate from the fulfilment `status`.

## Store settings — `/api/store-settings`

| Method | Route | Auth | Purpose |
|---|---|---|---|
| GET | `/api/store-settings` | — | Storefront branding/copy (store name, homepage hero text, search placeholder, AI business description), plus `homepageSections` (section keys in display order), `spotlightProductId`, `heroProductId`, `dropsLabel` (what the storefront calls drops; `"Drops"` unless renamed) and `contact` (the footer's contact details and social links; empty fields are null). Returns business-agnostic defaults, and the original homepage `["hero","categories","featured"]`, if nothing has been configured yet |
| PUT | `/api/store-settings` | Owner | Update the text settings (every field required). Leaves the homepage layout as it is |
| GET | `/api/store-policies` | — | The store's published policies, `[{kind, title, updatedAt}]`, in the order privacy, returns, terms (empty until the owner publishes one) |
| GET | `/api/store-policies/{kind}` | — | `{kind, title, body, updatedAt}`. `kind` is `privacy`, `returns` or `terms`; `404` if unpublished or unknown. `body` is plain text (`## ` headings, `- ` bullets), never HTML |
| PUT | `/api/store-policies/{kind}` | Owner | `{body}`: publishes or replaces the policy (trimmed, up to 20,000 characters, not blank). `400` otherwise |
| DELETE | `/api/store-policies/{kind}` | Owner | Unpublishes it. `204`, also when there was none |
| GET | `/api/store-policies/{kind}/template` | Owner | `{kind, title, body}`: a South African starting point (POPIA, ECT Act cooling-off, CPA) filled in with the store's name and contact details, with `[...]` placeholders. Saves nothing |
| PUT | `/api/store-settings/contact` | Owner | `{email, phone, whatsApp, address, instagramUrl, facebookUrl, tikTokUrl, youTubeUrl}`, all optional, replaced as a whole (a missing field is cleared); the text settings and layout are left as they are. WhatsApp needs the country code (`+27 …`). Each social link must be a page on that platform's own site (e.g. `instagram.com/name`) and is stored as https. `400` otherwise |
| PUT | `/api/store-settings/fulfilment` | Owner | `{offersCollection, offersDelivery, collectionDetails, deliveryDetails}`, replaced as a whole: which ways shoppers can get orders (at least one, else `400`) and the texts checkout shows for each (optional, up to 300 characters). New and existing stores offer both. The settings `GET` returns it as `fulfilment` |
| PUT | `/api/store-settings/homepage` | Owner | `{homepageSections, spotlightProductId, heroProductId, dropsLabel}`: the homepage layout, saved as a whole (a missing optional field clears it). `dropsLabel` renames drops on the storefront (spaces tidied, at most 40 characters; blank or missing means `"Drops"`). Keys: `hero`, `categories`, `featured`, `videos`, `spotlight`, `shelves`, `drops`; at least one, no repeats; the spotlight product and the hero image product (both optional) must be this store's. The hero uses the chosen product's photo while it's visible and has one, and otherwise picks a photo itself. `400` otherwise. See [ADR-017](./decisions/ADR-017-storefront-sections-and-youtube.md) |

## Store videos — `/api/store-videos`

YouTube videos for the storefront. Only the validated YouTube video id is stored; links are accepted as
`youtube.com/watch?v=`, `youtu.be/`, `/shorts/`, `/embed/` or `/live/` on YouTube's own hosts. Anything else (other
sites, embed HTML) is a `400` with a message. DTO: `{id, title, videoId, url, displayOrder, isActive}`.

| Method | Route | Auth | Purpose |
|---|---|---|---|
| GET | `/api/store-videos` | — | Active videos in display order; `includeInactive` for store admins |
| POST | `/api/store-videos` | Admin | `{title, url}` → `201`, added last |
| PUT | `/api/store-videos/{id}` | Admin | `{title, url}` |
| PUT | `/api/store-videos/order` | Admin | `{videoIds}`: the new order; must list each of the store's videos exactly once, else `400` |
| POST | `/api/store-videos/{id}/deactivate` | Admin | Hide from the storefront → `204` |
| POST | `/api/store-videos/{id}/reactivate` | Admin | Show again → `204` |
| DELETE | `/api/store-videos/{id}` | Admin | Delete for good → `204` (unlike products, nothing refers to a video) |

## AI — `/api/ai`

| Method | Route | Auth | Purpose |
|---|---|---|---|
| POST | `/api/ai/product-search` | — | `{query: "<free text>"}` → interpreted criteria + matching products (never a direct DB query from the model's output — see [AI architecture](./AI_ARCHITECTURE.md)) |
| POST | `/api/ai/recommendations` | — | `{productId}` → up to 3 recommended products, every ID validated against the real catalogue before being returned |
| POST | `/api/ai/admin-assistant` | Admin | `{question: "<free text>"}` → answer + which read-only tools were called, for transparency |
| POST | `/api/ai/product-draft` | StoreAdmin | Multipart: `notes` (up to 2,000 characters) and/or one `image` (JPEG, PNG or WebP, under 2 MB; the storefront resizes it to 1000 px first), at least one. Returns `{name, description, categoryId, suggestedCategoryName, price, variants: [{sku, colour, texture, size, length}], warnings}`. Nothing is saved and the photo isn't kept. Checked in code: `categoryId` is one of the store's active categories or null (a near-duplicate suggestion becomes the existing one), `price` only if that amount is in the notes, no stock, SKUs made by the API and unique in the store, and sentences with a claim a photo can't prove (`100%`, silk, leather, "made in"…) removed unless the notes say it; `warnings` say what changed. `400` for empty input, long notes or a wrong/large photo; `503` if the AI is unavailable |

All three AI endpoints return `503` (with a safe, generic message — the real error is logged
server-side only) if the AI provider is unreachable or misconfigured; every other part of the API
is unaffected.
