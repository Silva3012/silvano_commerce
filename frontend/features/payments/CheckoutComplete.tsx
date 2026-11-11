"use client";

import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import { useCart } from "@/features/cart/CartContext";
import { getOrderPayment } from "@/features/payments/api";
import { useStore } from "@/lib/use-store";
import { storePath } from "@/lib/store-path";

type State = "checking" | "paid" | "waiting" | "unknown";

/**
 * Where PayFast sends the shopper after paying. Coming back here doesn't prove anything was paid: only PayFast's
 * own notification to the API does, and it can arrive a few seconds after the shopper. So this asks the API until
 * the order shows as paid, for up to about half a minute.
 */
export function CheckoutComplete({ orderId }: { orderId: string }) {
  const store = useStore();
  const { clearCart } = useCart();
  const [state, setState] = useState<State>("checking");
  // clearCart is a new function on every cart change; keep the latest without restarting the checks.
  const clearCartRef = useRef(clearCart);
  useEffect(() => {
    clearCartRef.current = clearCart;
  }, [clearCart]);

  useEffect(() => {
    let cancelled = false;
    let attempts = 0;
    async function check() {
      attempts++;
      try {
        const payment = await getOrderPayment(store, orderId);
        if (cancelled) return;
        if (payment.paymentStatus === "Paid") {
          clearCartRef.current();
          setState("paid");
          return;
        }
      } catch {
        if (!cancelled) setState("unknown");
        return;
      }
      if (attempts >= 15) setState("waiting");
      else setTimeout(check, 2000);
    }
    check();
    return () => {
      cancelled = true;
    };
  }, [store, orderId]);

  return (
    <main className="flex-1 max-w-3xl mx-auto px-6 py-10 w-full">
      {state === "checking" && (
        <>
          <h1 className="font-display text-2xl font-medium mb-2">Confirming your payment…</h1>
          <p className="text-sm text-ink-muted">Waiting for PayFast to confirm. This usually takes a few seconds.</p>
        </>
      )}
      {state === "paid" && (
        <>
          <h1 className="font-display text-2xl font-medium mb-2">Payment received</h1>
          <p className="text-sm text-ink-muted mb-2">
            Order {orderId.slice(0, 8)} is paid. We&apos;ve emailed you a confirmation.
          </p>
          <p className="text-sm text-warning-text mb-6">This was a PayFast sandbox payment: no real money moved.</p>
        </>
      )}
      {state === "waiting" && (
        <>
          <h1 className="font-display text-2xl font-medium mb-2">Waiting for PayFast</h1>
          <p className="text-sm text-ink-muted mb-6">
            PayFast hasn&apos;t confirmed your payment yet. You&apos;ll get a confirmation email as soon as it does. If you
            cancelled on PayFast, your cart is still here.
          </p>
        </>
      )}
      {state === "unknown" && (
        <>
          <h1 className="font-display text-2xl font-medium mb-2">We couldn&apos;t find that order</h1>
          <p className="text-sm text-ink-muted mb-6">Check your email for a confirmation, or contact the store.</p>
        </>
      )}
      <Link href={storePath(store, "/products")} className="inline-block text-sm underline">
        Continue shopping
      </Link>
    </main>
  );
}
