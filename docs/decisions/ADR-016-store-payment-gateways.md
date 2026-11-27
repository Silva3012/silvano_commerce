# ADR-016: Each Store Connects Its Own Payment Gateway

**Status:** Accepted. Built for the beta (B7) as **PayFast, sandbox only**: no real money moves. See "Beta
implementation" at the end. Extended by [ADR-020](./ADR-020-multiple-payment-gateways.md): several gateways per
store (PayFast and Yoco first), one adapter each, the shopper choosing at checkout.

## Context

Silvano Commerce is a multi-store platform (ADR-011). When payments are added, each store must be paid
into its own account, and stores already use different South African gateways: Store A might be on
Ozow, Store B on Peach Payments. The platform has to accommodate that rather than force one gateway.

There are two broad ways a platform can take payments:

1. **Each store connects its own gateway merchant account.** The shopper pays the store's gateway
   directly; money settles to the store's bank. The platform only creates the checkout and receives the
   payment notification.
2. **The platform collects and pays out (marketplace).** Money lands in the platform's account first.
   In South Africa, collecting funds on behalf of others makes the platform a Third Party Payment
   Provider, which must be registered with PASA through a sponsoring bank. The platform would also own
   refunds, chargebacks and fraud.

Gateways a South African store is likely to already have: PayFast, Ozow (instant EFT), Yoco, Peach
Payments, Paystack (also the only route to Stripe in South Africa), iKhokha, PayGate/DPO, Stitch. All of
them offer a hosted checkout plus a server-to-server notification, which is what the per-store model
needs. Their split-payment features don't fit: PayFast's needs both sides to be PayFast merchants, and
Paystack's subaccounts route money through the platform's own Paystack account.

## Decision

**Option 1: each store brings its own gateway account. The platform never holds funds.**

- **Application:** an `IPaymentGateway` port: create a checkout for an order (returns a redirect URL),
  and verify an incoming notification (returns a verified result or a rejection). Same pattern as
  `IEmailSender` and `IImageStorage`.
- **Infrastructure:** one adapter per provider (`PayFastGateway`, `OzowGateway`, `YocoGateway`, ...),
  each owning that provider's signing and verification rules.
- **Domain:** `StorePaymentSettings` (store-owned): provider, merchant id, encrypted key and passphrase.
  One active gateway per store to start.
- **API:** a public notification endpoint per provider (`POST /api/payment-notifications/{provider}`). It runs
  without `X-Store`; the store is found from the payment reference, then the request is verified with
  that store's credentials.

Rules:
- **Hosted checkout only.** The shopper is redirected to the gateway's payment page; card details never
  reach Silvano Commerce, which keeps PCI scope minimal.
- **An order becomes paid only from a verified notification**, never from the browser's return
  redirect. Verify the signature, then check the amount against the backend's own order total.
- **Notifications are idempotent**: a repeat notification for a paid order changes nothing.
- **Credentials are encrypted at rest** and never shown back in the admin UI. Only Owners can change
  them (`StoreOwner` policy).
- **Test mode per store**, pointing at the provider's sandbox.
- **Order lifecycle gains an awaiting-payment state**, and unpaid orders release their stock after a
  timeout. This overlaps the stock-reservation work already expected after the beta.

**Order of support:** PayFast first (most common among South African SMEs, cards and EFT in one
integration, free sandbox). The next one or two are chosen from what beta testers say they use; the
feedback form should ask.

**Platform revenue** comes from billing stores separately (for example a monthly subscription), since
the platform doesn't sit in the payment flow to take a percentage.

## Consequences

- No PASA registration or bank sponsorship is needed while the platform never holds funds.
- Refunds, chargebacks and payouts stay between the store and its gateway.
- Each new gateway is a self-contained adapter plus admin settings form.
- The platform stores high-value secrets (merchant credentials). They need encryption, owner-only
  access and audit-friendly handling under POPIA.
- A store must already have, or open, a merchant account with a supported gateway before it can take
  real payments.
- There is no automatic per-sale commission.

## Alternatives considered

- **Platform collects and pays out.** Simplest for taking a commission, but requires PASA Third Party
  Payment Provider registration and a sponsoring bank, and makes the platform liable for refunds and
  chargebacks. Not viable for a small business at this stage.
- **One platform-wide gateway with split payments** (PayFast Split Payments, Paystack subaccounts).
  Forces every store onto the same gateway, which contradicts the requirement, and Paystack's model still
  routes funds through the platform's account.
- **Embedded card fields instead of hosted checkout.** A smoother checkout, but brings card data closer
  to the platform and differs per gateway. Can be revisited per provider later.

## Beta implementation

Payments were brought into the beta with three constraints: PayFast only, sandbox only, and stores without a
gateway keep taking test orders (nothing to pay).

- **Flow.** Placing an order at a store with PayFast connected reserves the stock and saves the order with
  `PaymentStatus = AwaitingPayment`. The response carries a signed form, and the browser posts it to PayFast's
  sandbox payment page. PayFast then posts an ITN to `POST /api/payment-notifications/payfast`, and the order
  becomes `Paid`. The order emails go out at that point, not at placement. A shopper who cancels on PayFast lands on
  `/s/{slug}/checkout/cancelled`, which releases the order straight away. An order never paid is released by a
  background job after 60 minutes (`Payments:UnpaidOrderMinutes`). Releasing uses the admin's cancel path, so stock
  comes back the same way.
- **Payment status is separate from `OrderStatus`.** `NotRequired`, `AwaitingPayment` and `Paid` sit beside the
  existing Pending/Confirmed/Completed/Cancelled lifecycle, which is unchanged. A payment that arrives after the
  order was released is recorded as Paid on a Cancelled order, and the stock is not re-reserved, since it may have
  sold. Admin shows that order as "Paid after cancelling: refund in PayFast".
- **Notifications run without a store.** PayFast sends no `X-Store` header, so `TenantResolutionMiddleware` lets
  `/api/payment-notifications` through. `PaymentService` reads the order id, looks up only that order's store
  (the one cross-store read, via `IgnoreQueryFilters`), sets it as current, and verifies with that store's own
  credentials. Everything after that is store-scoped as usual.
- **Verification** follows PayFast's own SDK:
  1. The MD5 signature over the fields in the order they were posted, plus the passphrase.
  2. The merchant id must be the store's.
  3. PayFast's server-side `/eng/query/validate` must answer `VALID`.
  4. The amount must match the order's own total.
  5. The payment status must be `COMPLETE`.

  Repeat ITNs are no-ops. The body is read raw (`[RawFormBody]` stops MVC consuming it), because the signature
  depends on field order.
- **PayFast's source-IP check is not done.** Behind Azure Container Apps' ingress the caller's address isn't
  reliable. The signature and the server-to-server validate call already prove the ITN came from PayFast for that
  merchant.
- **Sandbox only, enforced in config.** `Payments:PayFast:BaseUrl` defaults to `https://sandbox.payfast.co.za`, and
  the API refuses to start with any other value. Owners connect their own PayFast sandbox account. (A one-click
  option for PayFast's shared public test merchant, `10000100` from PayFast's SDK examples, was removed in November
  2026: PayFast's sandbox stopped accepting payments signed with its published passphrase, likely because anyone can
  change a shared account's settings. The API now refuses that merchant ID, and the admin page warns a store still
  connected to it.)
- **Credentials are encrypted with ASP.NET Core Data Protection**, with its keys in the database
  (`DataProtectionKeys`). Every replica and restart can then decrypt, with nothing to configure by hand. Only Owners
  can see or change the gateway (`/api/store-payments`, `StoreOwner` policy), and the secrets are never returned.
  The trade-off is that the keys sit in the same database as the ciphertext. That's acceptable for sandbox
  credentials. Before live payments, move the key ring to Key Vault.
- **Public payment-state endpoints** (`GET /api/payments/orders/{id}`, `POST .../release`) are store-scoped and rely
  on order ids being random GUIDs. They return only the payment state. That's acceptable for the sandbox beta;
  revisit before live payments (for example, a per-order secret in the return URL).
- **Verified against the real sandbox.** A checkout form produced by the API was accepted by PayFast's sandbox (it
  redirected to its payment page). The same form with the amount changed was rejected with "signature does not
  match". The ITN round trip against real PayFast needs a public API address, so it's checked on staging.

### Before live payments

1. Move the Data Protection keys to Key Vault.
2. Add a per-order secret to the return/cancel URLs.
3. Write refund handling and legal pages (terms, refunds, privacy).
4. Add a live-mode switch per store, behind a deliberate owner action.
5. Lift the sandbox-only startup check.
