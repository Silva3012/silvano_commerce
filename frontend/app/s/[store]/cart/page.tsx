"use client";

import { useStore } from "@/lib/use-store";
import { useEffect, useState } from "react";
import Link from "next/link";
import { useCart } from "@/features/cart/CartContext";
import { QuantityStepper } from "@/features/cart/QuantityStepper";
import { useCustomer } from "@/features/account/CustomerContext";
import { createOrder } from "@/features/orders/api";
import { getPaymentMethods, goToPayment } from "@/features/payments/api";
import { PaymentChoice } from "@/features/checkout/PaymentChoice";
import { PaymentMethodOption } from "@/types/payments";
import { getStorePolicies } from "@/features/store-policies/api";
import { getStoreSettings } from "@/features/store-settings/api";
import {
  EMPTY_ADDRESS,
  FulfilmentChoice,
  FulfilmentFields,
  defaultMethod,
  describeFulfilment,
} from "@/features/checkout/FulfilmentFields";
import { StoreFulfilment } from "@/types/store-settings";
import { clearChannel, readChannel } from "@/features/channel/channel";
import { StorePolicySummary } from "@/types/store-policy";
import { Order } from "@/types/order";
import { storePath } from "@/lib/store-path";
import { formatRand } from "@/lib/money";

export default function CartPage() {
  const store = useStore();
  const { items, removeItem, updateQuantity, clearCart, totalPrice, totalItems } = useCart();
  const [checkingOut, setCheckingOut] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [confirmedOrder, setConfirmedOrder] = useState<Order | null>(null);
  const customer = useCustomer();
  const [customerName, setCustomerName] = useState(customer?.name ?? "");
  // A signed-in shopper's orders go to their account, so their email isn't editable here.
  const [customerEmail, setCustomerEmail] = useState(customer?.email ?? "");
  // Required: the store's way to reach the shopper about this order. Filled in from their account when signed in.
  const [phone, setPhone] = useState(customer?.phone ?? "");
  // POPIA: marketing needs the shopper's own opt-in, so this always starts unticked.
  const [marketingConsent, setMarketingConsent] = useState(false);
  // The ways this store takes payment (test/sandbox gateways in the beta); none means test orders. The shopper picks
  // one when there are several; the first is chosen until they do.
  const [paymentMethods, setPaymentMethods] = useState<PaymentMethodOption[]>([]);
  const [chosenProvider, setChosenProvider] = useState<string | null>(null);
  const paymentMethod = paymentMethods.find((m) => m.provider === chosenProvider) ?? paymentMethods[0] ?? null;

  // Which ways the store offers (both until its settings arrive) and the address shown for collection.
  const [offers, setOffers] = useState<StoreFulfilment>({
    offersCollection: true,
    offersDelivery: true,
    collectionDetails: null,
    deliveryDetails: null,
  });
  const [storeAddress, setStoreAddress] = useState<string | null>(null);
  const [fulfilment, setFulfilment] = useState<FulfilmentChoice>({ method: "Collection", address: EMPTY_ADDRESS, note: "" });

  // Delivery offers and payment methods decide what the order button does (pay on a gateway, or a test order), so
  // the button only appears once both have loaded. Until then a PayFast store could look like a test-order store.
  const [optionsStatus, setOptionsStatus] = useState<"loading" | "ready" | "error">("loading");
  const [optionsAttempt, setOptionsAttempt] = useState(0);

  useEffect(() => {
    let cancelled = false;
    Promise.all([getStoreSettings(store), getPaymentMethods(store)])
      .then(([settings, methods]) => {
        if (cancelled) return;
        setOffers(settings.fulfilment);
        setStoreAddress(settings.contact.address);
        setFulfilment((current) => ({ ...current, method: defaultMethod(settings.fulfilment) }));
        setPaymentMethods(methods);
        setOptionsStatus("ready");
      })
      .catch(() => {
        if (!cancelled) setOptionsStatus("error");
      });
    return () => {
      cancelled = true;
    };
  }, [store, optionsAttempt]);

  function retryOptions() {
    setOptionsStatus("loading");
    setOptionsAttempt((n) => n + 1);
  }

  // The store's published policies, so checkout can link its terms and returns policy (none until the owner
  // publishes). Optional: checkout works without them.
  const [policies, setPolicies] = useState<StorePolicySummary[]>([]);

  useEffect(() => {
    getStorePolicies(store)
      .then(setPolicies)
      .catch(() => setPolicies([]));
  }, [store]);

  async function handleCheckout(e: React.FormEvent) {
    e.preventDefault();
    if (optionsStatus !== "ready" || submitting) return;
    setSubmitting(true);
    setError(null);

    try {
      const order = await createOrder(store, {
        customerName,
        customerEmail,
        phone,
        channel: readChannel(store),
        marketingConsent,
        fulfilment: {
          method: fulfilment.method,
          address: fulfilment.method === "Delivery" ? fulfilment.address : null,
          note: fulfilment.note.trim() || null,
        },
        items: items.map((item) => ({
          productVariantId: item.productVariantId,
          quantity: item.quantity,
        })),
        paymentProvider: paymentMethod?.provider ?? null,
      });
      // The order is placed (paid or not), so the link that brought them here has done its job.
      clearChannel(store);
      if (order.payment) {
        // The stock is now reserved. The cart stays until the gateway confirms payment, in case the shopper cancels there.
        goToPayment(order.payment);
        return;
      }
      setConfirmedOrder(order);
      clearCart();
      setSubmitting(false);
    } catch (err) {
      setError(checkoutErrorMessage(err));
      setSubmitting(false);
    }
  }

  if (confirmedOrder) {
    return (
      <main className="flex-1 max-w-3xl mx-auto px-6 py-10 w-full">
        <h1 ref={arriveAt} tabIndex={-1} className="font-display text-2xl font-medium mb-3 outline-none scroll-mt-6">
          Order confirmed
        </h1>
        <p className="mb-2">
          A confirmation is on its way to <span className="font-medium break-words">{customerEmail}</span>, with a link
          to follow your order.
        </p>
        {confirmedOrder.fulfilment && (
          <p className="text-sm mb-2" data-testid="order-fulfilment">
            {describeFulfilment(confirmedOrder.fulfilment.method, confirmedOrder.fulfilment.address)}
          </p>
        )}
        <p className="text-sm text-warning-text mb-2">This was a test order: no payment was taken.</p>
        <p className="text-xs text-ink-muted mb-6 break-words">Order reference {confirmedOrder.id}</p>

        <div className="divide-y divide-border border border-border rounded-lg bg-surface">
          {confirmedOrder.items.map((item) => (
            <div key={item.id} className="p-4 flex items-center gap-4">
              <div className="min-w-0 flex-1">
                <p className="font-medium break-words">{item.productName}</p>
                <p className="text-sm text-ink-muted">{item.selectedVariation}</p>
              </div>
              <p className="text-sm text-ink-muted tabular-nums">&times; {item.quantity}</p>
              <p className="w-24 text-right font-medium tabular-nums">{formatRand(item.subtotal)}</p>
            </div>
          ))}
        </div>

        <div className="mt-6 flex justify-end items-center gap-4">
          <span className="text-ink-muted">Total</span>
          <span className="text-xl font-semibold tabular-nums">{formatRand(confirmedOrder.totalAmount)}</span>
        </div>

        <Link href={storePath(store, "/products")} className="inline-block mt-6 text-sm underline">
          Continue shopping
        </Link>
      </main>
    );
  }

  if (items.length === 0) {
    return (
      <main className="flex-1 max-w-3xl mx-auto px-6 py-10 w-full">
        <h1 className="font-display text-2xl font-medium mb-4">Cart</h1>
        <p className="text-ink-muted">Your cart is empty.</p>
        <Link href={storePath(store, "/products")} className="inline-block mt-4 text-sm underline">
          Browse products
        </Link>
      </main>
    );
  }

  const total = formatRand(totalPrice);
  const submitLabel = paymentMethod
    ? submitting
      ? `Going to ${paymentMethod.displayName}...`
      : `Pay with ${paymentMethod.displayName} · ${total}`
    : submitting
      ? "Placing order..."
      : `Place test order · ${total}`;

  return (
    <main className="flex-1 max-w-3xl mx-auto px-6 pt-10 pb-6 sm:pb-10 w-full">
      <h1 className="font-display text-2xl font-medium mb-6">Cart</h1>

      <ul className="divide-y divide-border border border-border rounded-lg bg-surface">
        {items.map((item) => {
          const label = item.selectedVariation ? `${item.productName} (${item.selectedVariation})` : item.productName;
          return (
            <li
              key={item.productVariantId}
              className="grid grid-cols-[minmax(0,1fr)_auto] items-center gap-x-4 gap-y-3 p-4 sm:grid-cols-[minmax(0,1fr)_auto_6rem_auto]"
            >
              <div className="min-w-0 self-start sm:self-center">
                <Link
                  href={storePath(store, `/products/${item.productId}`)}
                  className="font-medium break-words hover:underline"
                >
                  {item.productName}
                </Link>
                <p className="text-sm text-ink-muted break-words">{item.selectedVariation}</p>
                <p className="text-sm text-ink-muted tabular-nums">{formatRand(item.unitPrice)} each</p>
              </div>
              <button
                type="button"
                onClick={() => removeItem(item.productVariantId)}
                aria-label={`Remove ${label}`}
                className="-mr-2 min-h-11 self-start justify-self-end px-2 text-sm text-ink-muted underline-offset-4 hover:text-accent hover:underline sm:col-start-4 sm:row-start-1 sm:self-center"
              >
                Remove
              </button>
              <div className="sm:col-start-2 sm:row-start-1">
                <QuantityStepper
                  quantity={item.quantity}
                  label={label}
                  onChange={(quantity) => updateQuantity(item.productVariantId, quantity)}
                />
              </div>
              <p className="justify-self-end text-right font-medium tabular-nums sm:col-start-3 sm:row-start-1">
                {formatRand(item.unitPrice * item.quantity)}
              </p>
            </li>
          );
        })}
      </ul>

      <div className="mt-4 flex items-baseline justify-between gap-4 px-4 sm:justify-end sm:px-0">
        <span className="text-ink-muted">
          Total <span className="text-sm">({totalItems === 1 ? "1 item" : `${totalItems} items`})</span>
        </span>
        <span className="text-xl font-semibold tabular-nums">{total}</span>
      </div>

      {!checkingOut ? (
        <ActionBar>
          <button type="button" onClick={() => setCheckingOut(true)} className={primaryButton}>
            Checkout · {total}
          </button>
        </ActionBar>
      ) : (
        <form
          onSubmit={handleCheckout}
          className="mt-10 space-y-4 sm:mt-6 sm:rounded-lg sm:border sm:border-border sm:bg-surface sm:p-5"
        >
          <h2 ref={arriveAt} tabIndex={-1} className="font-display text-xl font-medium outline-none scroll-mt-6 sm:font-sans sm:text-base">
            Your details
          </h2>
          {customer ? (
            <p className="text-sm text-ink-muted">Signed in as {customer.email}. This order will appear in your account.</p>
          ) : (
            <p className="text-sm text-ink-muted">
              Checking out as a guest.{" "}
              <Link href={storePath(store, "/account/login")} className="font-medium text-ink hover:text-accent">
                Sign in
              </Link>{" "}
              to see this order in your account later.
            </p>
          )}
          <div>
            <label htmlFor="customerName" className="block text-sm text-ink-muted mb-1">
              Name
            </label>
            <input
              id="customerName"
              type="text"
              required
              autoComplete="name"
              value={customerName}
              onChange={(e) => setCustomerName(e.target.value)}
              className="w-full border border-border rounded-lg px-3 py-2.5 text-base sm:py-2 sm:text-sm"
            />
          </div>
          <div>
            <label htmlFor="customerEmail" className="block text-sm text-ink-muted mb-1">
              Email
            </label>
            <input
              id="customerEmail"
              type="email"
              required
              autoComplete="email"
              value={customerEmail}
              readOnly={customer !== null}
              onChange={(e) => setCustomerEmail(e.target.value)}
              className="w-full border border-border rounded-lg px-3 py-2.5 text-base sm:py-2 sm:text-sm read-only:bg-stone read-only:text-ink-muted"
            />
          </div>
          <div>
            <label htmlFor="customerPhone" className="block text-sm text-ink-muted mb-1">
              Phone
            </label>
            <input
              id="customerPhone"
              type="tel"
              required
              autoComplete="tel"
              inputMode="tel"
              maxLength={30}
              placeholder="082 123 4567"
              aria-describedby="customerPhoneHelp"
              value={phone}
              onChange={(e) => setPhone(e.target.value)}
              className="w-full border border-border rounded-lg px-3 py-2.5 text-base sm:py-2 sm:text-sm"
            />
            <p id="customerPhoneHelp" className="text-xs text-ink-muted mt-1">
              Only for the store to contact you about this order.
            </p>
          </div>
          {customer?.marketingConsent ? (
            <p className="text-sm text-ink-muted">You get news and offers from this store. You can change that in your account.</p>
          ) : (
            <label className="flex items-start gap-2.5 text-sm">
              <input
                type="checkbox"
                checked={marketingConsent}
                onChange={(e) => setMarketingConsent(e.target.checked)}
                className="mt-0.5 h-4 w-4"
              />
              <span>
                Send me news and offers from this store.{" "}
                <span className="text-ink-muted">Optional. You can unsubscribe at any time.</span>
              </span>
            </label>
          )}
          {optionsStatus === "ready" ? (
            <>
              <FulfilmentFields offers={offers} storeAddress={storeAddress} value={fulfilment} onChange={setFulfilment} />
              <PaymentChoice methods={paymentMethods} value={paymentMethod?.provider ?? null} onChange={setChosenProvider} />
              <CheckoutPolicies store={store} policies={policies} />
              {/* The one beta notice at checkout, next to the button it explains. */}
              <p className="text-sm text-ink-muted">
                <span className="font-semibold text-warning-text">Beta</span> &middot;{" "}
                {paymentMethod
                  ? `You'll pay on ${paymentMethod.displayName}'s test (sandbox) page, so no real money moves.`
                  : "This is a test order, so no payment is taken."}
              </p>
              {error && (
                <p role="alert" className="rounded-lg border border-red-700/40 bg-red-50 px-3 py-2 text-sm text-red-800">
                  {error}
                </p>
              )}
              <ActionBar>
                <button type="submit" disabled={submitting} className={primaryButton}>
                  {submitLabel}
                </button>
              </ActionBar>
            </>
          ) : optionsStatus === "loading" ? (
            <p role="status" className="text-sm text-ink-muted py-3">
              Loading delivery and payment options...
            </p>
          ) : (
            <div role="alert" className="rounded-lg border border-border px-3 py-3 text-sm space-y-2">
              <p>We couldn&apos;t load this store&apos;s delivery and payment options. Your cart and details are kept.</p>
              <button
                type="button"
                onClick={retryOptions}
                className="min-h-11 rounded-lg border border-ink px-4 font-medium hover:bg-stone"
              >
                Try again
              </button>
            </div>
          )}
        </form>
      )}
    </main>
  );
}

/**
 * Brings a step that just appeared (the details form after "Checkout", the confirmation after placing the order)
 * into view and moves focus to its heading, so a phone user isn't left looking at the old position and a screen
 * reader announces the new step. Module-level, so React calls it once when the heading mounts, not on every render.
 */
function arriveAt(heading: HTMLElement | null) {
  if (!heading) return;
  const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  heading.scrollIntoView({ block: "start", behavior: reduceMotion ? "auto" : "smooth" });
  heading.focus({ preventScroll: true });
}

const primaryButton =
  "w-full min-h-12 rounded-lg px-6 text-[15px] font-semibold bg-ink text-white tabular-nums disabled:opacity-40 sm:w-auto";

/**
 * Where the page's main action sits. On a phone it stays at the bottom of the screen while the shopper scrolls
 * through a long cart or form, so the next step (and what it costs) is always in reach; from sm up it sits in the
 * flow, right-aligned under the total.
 */
function ActionBar({ children }: { children: React.ReactNode }) {
  return (
    <div className="sticky bottom-0 z-10 -mx-6 mt-6 border-t border-border bg-background px-6 pt-3 pb-[calc(0.75rem+env(safe-area-inset-bottom))] sm:static sm:mx-0 sm:flex sm:justify-end sm:border-0 sm:bg-transparent sm:p-0">
      {children}
    </div>
  );
}

/**
 * What to tell the shopper when placing the order fails. The API's own message when it gives one (sold out, a bad
 * phone number, a payment that couldn't start); otherwise a plain explanation by kind. The cart is never cleared on
 * failure, so every message can promise that.
 */
function checkoutErrorMessage(err: unknown): string {
  if (!(err instanceof Error)) return "Something went wrong. Your cart is saved; please try again.";
  const match = /^API error (\d+): ([\s\S]*)$/.exec(err.message);
  if (!match) {
    // fetch() itself failed: offline, a dropped connection, or the API unreachable.
    return "We couldn't reach the store. Check your connection and try again. Your cart is saved.";
  }
  const status = Number(match[1]);
  const body = match[2].trim().replace(/^"(.*)"$/, "$1");
  const readable = body.length > 0 && body.length <= 300 && !body.startsWith("<") && !body.startsWith("{");
  if (readable) return body;
  if (status === 429) return "Too many attempts. Wait a minute, then try again. Your cart is saved.";
  if (status >= 500) return "Something went wrong on our side. Your cart is saved; please try again in a moment.";
  return "We couldn't place your order. Check your details and try again.";
}

/** "By placing your order you agree to our terms and conditions and returns and refunds policy." Hidden when neither is published. */
function CheckoutPolicies({ store, policies }: { store: string; policies: StorePolicySummary[] }) {
  const relevant = policies.filter((p) => p.kind === "terms" || p.kind === "returns");
  if (relevant.length === 0) return null;
  return (
    <p className="text-sm text-ink-muted">
      By placing your order you agree to our{" "}
      {relevant.map((policy, i) => (
        <span key={policy.kind}>
          {i > 0 && " and "}
          <Link href={storePath(store, `/policies/${policy.kind}`)} target="_blank" className="underline">
            {policy.title.toLowerCase()}
          </Link>
        </span>
      ))}
      .
    </p>
  );
}
