"use client";

import { useStore } from "@/lib/use-store";
import { useEffect, useState } from "react";
import Link from "next/link";
import { useCart } from "@/features/cart/CartContext";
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

export default function CartPage() {
  const store = useStore();
  const { items, removeItem, updateQuantity, clearCart, totalPrice } = useCart();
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

  useEffect(() => {
    getStoreSettings(store)
      .then((settings) => {
        setOffers(settings.fulfilment);
        setStoreAddress(settings.contact.address);
        setFulfilment((current) => ({ ...current, method: defaultMethod(settings.fulfilment) }));
      })
      .catch(() => {});
  }, [store]);

  // The store's published policies, so checkout can link its terms and returns policy (none until the owner publishes).
  const [policies, setPolicies] = useState<StorePolicySummary[]>([]);

  useEffect(() => {
    getStorePolicies(store)
      .then(setPolicies)
      .catch(() => setPolicies([]));
  }, [store]);

  useEffect(() => {
    getPaymentMethods(store)
      .then(setPaymentMethods)
      .catch(() => setPaymentMethods([]));
  }, [store]);

  async function handleCheckout(e: React.FormEvent) {
    e.preventDefault();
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
      setError(err instanceof Error ? err.message.replace(/^API error \d+: /, "") : "Something went wrong.");
      setSubmitting(false);
    }
  }

  if (confirmedOrder) {
    return (
      <main className="flex-1 max-w-3xl mx-auto px-6 py-10 w-full">
        <h1 className="font-display text-2xl font-medium mb-2">Order confirmed</h1>
        <p className="text-sm text-ink-muted mb-2">
          Order {confirmedOrder.id} &middot; Status: {confirmedOrder.status}
        </p>
        <p className="text-sm text-warning-text mb-2">This was a test order: no payment was taken.</p>
        {confirmedOrder.fulfilment && (
          <p className="text-sm mb-6" data-testid="order-fulfilment">
            {describeFulfilment(confirmedOrder.fulfilment.method, confirmedOrder.fulfilment.address)}
          </p>
        )}

        <div className="divide-y divide-border border border-border rounded-lg bg-surface">
          {confirmedOrder.items.map((item) => (
            <div key={item.id} className="p-4 flex items-center gap-4">
              <div className="flex-1">
                <p className="font-medium">{item.productName}</p>
                <p className="text-sm text-ink-muted">{item.selectedVariation}</p>
              </div>
              <p className="text-sm text-ink-muted">x{item.quantity}</p>
              <p className="w-24 text-right font-medium">R{item.subtotal.toFixed(2)}</p>
            </div>
          ))}
        </div>

        <div className="mt-6 flex justify-end items-center gap-4">
          <span className="text-ink-muted">Total</span>
          <span className="text-xl font-semibold">R{confirmedOrder.totalAmount.toFixed(2)}</span>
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

  return (
    <main className="flex-1 max-w-3xl mx-auto px-6 py-10 w-full">
      <h1 className="font-display text-2xl font-medium mb-6">Cart</h1>

      <div className="divide-y divide-border border border-border rounded-lg bg-surface">
        {items.map((item) => (
          <div key={item.productVariantId} className="p-4 flex items-center gap-4">
            <div className="flex-1">
              <Link href={storePath(store, `/products/${item.productId}`)} className="font-medium hover:underline">
                {item.productName}
              </Link>
              <p className="text-sm text-ink-muted">{item.selectedVariation}</p>
              <p className="text-sm text-ink-muted">R{item.unitPrice.toFixed(2)} each</p>
            </div>
            <input
              type="number"
              min={1}
              value={item.quantity}
              onChange={(e) => updateQuantity(item.productVariantId, Number(e.target.value))}
              className="w-16 border border-border rounded-lg px-2 py-1 text-sm text-center"
            />
            <p className="w-24 text-right font-medium">R{(item.unitPrice * item.quantity).toFixed(2)}</p>
            <button
              type="button"
              onClick={() => removeItem(item.productVariantId)}
              className="text-sm text-ink-muted hover:text-accent"
            >
              Remove
            </button>
          </div>
        ))}
      </div>

      <div className="mt-6 flex justify-end items-center gap-4">
        <span className="text-ink-muted">Total</span>
        <span className="text-xl font-semibold">R{totalPrice.toFixed(2)}</span>
      </div>

      {!checkingOut ? (
        <div className="mt-6 flex justify-end">
          <button
            type="button"
            onClick={() => setCheckingOut(true)}
            className="rounded-lg px-6 py-3 text-[15px] font-semibold bg-ink text-white"
          >
            Checkout
          </button>
        </div>
      ) : (
        <form onSubmit={handleCheckout} className="mt-6 border border-border rounded-lg bg-surface p-5 space-y-3.5">
          <h2 className="font-medium">Your details</h2>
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
              value={customerName}
              onChange={(e) => setCustomerName(e.target.value)}
              className="w-full border border-border rounded-lg px-3 py-2 text-sm"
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
              value={customerEmail}
              readOnly={customer !== null}
              onChange={(e) => setCustomerEmail(e.target.value)}
              className="w-full border border-border rounded-lg px-3 py-2 text-sm read-only:bg-stone read-only:text-ink-muted"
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
              value={phone}
              onChange={(e) => setPhone(e.target.value)}
              className="w-full border border-border rounded-lg px-3 py-2 text-sm"
            />
            <p className="text-xs text-ink-muted mt-1">Only for the store to contact you about this order.</p>
          </div>
          {customer?.marketingConsent ? (
            <p className="text-sm text-ink-muted">You get news and offers from this store. You can change that in your account.</p>
          ) : (
            <label className="flex items-start gap-2.5 text-sm">
              <input
                type="checkbox"
                checked={marketingConsent}
                onChange={(e) => setMarketingConsent(e.target.checked)}
                className="mt-0.5"
              />
              <span>
                Send me news and offers from this store.{" "}
                <span className="text-ink-muted">Optional. You can unsubscribe at any time.</span>
              </span>
            </label>
          )}
          <FulfilmentFields offers={offers} storeAddress={storeAddress} value={fulfilment} onChange={setFulfilment} />
          <PaymentChoice methods={paymentMethods} value={paymentMethod?.provider ?? null} onChange={setChosenProvider} />
          {error && <p className="text-sm text-red-600">{error}</p>}
          <p className="text-sm rounded-lg bg-warning-bg text-warning-text px-3 py-2">
            {paymentMethod
              ? `You'll pay on ${paymentMethod.displayName}'s test (sandbox) page. This store is part of a beta: no real money moves.`
              : "This store is part of a beta: your order is a test order and no payment is taken."}
          </p>
          <CheckoutPolicies store={store} policies={policies} />
          <button
            type="submit"
            disabled={submitting}
            className="rounded-lg px-6 py-3 text-[15px] font-semibold bg-ink text-white disabled:opacity-40"
          >
            {paymentMethod
              ? submitting
                ? `Going to ${paymentMethod.displayName}...`
                : `Pay with ${paymentMethod.displayName}`
              : submitting
                ? "Placing order..."
                : "Place test order"}
          </button>
        </form>
      )}
    </main>
  );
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
