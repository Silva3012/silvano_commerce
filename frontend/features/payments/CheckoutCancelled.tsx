"use client";

import Link from "next/link";
import { useEffect } from "react";
import { releaseUnpaidOrder } from "@/features/payments/api";
import { useStore } from "@/lib/use-store";
import { storePath } from "@/lib/store-path";

/** Where PayFast sends a shopper who cancelled. The unpaid order is released now so its stock goes back on sale. */
export function CheckoutCancelled({ orderId }: { orderId: string }) {
  const store = useStore();

  useEffect(() => {
    // Best effort: an order nobody releases expires on its own within the hour.
    releaseUnpaidOrder(store, orderId).catch(() => {});
  }, [store, orderId]);

  return (
    <main className="flex-1 max-w-3xl mx-auto px-6 py-10 w-full">
      <h1 className="font-display text-2xl font-medium mb-2">Payment cancelled</h1>
      <p className="text-sm text-ink-muted mb-6">Nothing was paid, and your cart is still here if you&apos;d like to try again.</p>
      <Link href={storePath(store, "/cart")} className="inline-block rounded-lg px-6 py-3 text-[15px] font-semibold bg-ink text-white">
        Back to cart
      </Link>
    </main>
  );
}
