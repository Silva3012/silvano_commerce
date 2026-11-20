import type { Metadata } from "next";
import Link from "next/link";
import { getOrderStatus } from "@/features/orders/api";
import { storePath } from "@/lib/store-path";
import { FulfilmentStatus, ShopperOrder } from "@/types/order";

export const metadata: Metadata = { title: "Your order", robots: { index: false } };

const SA_TIME: Intl.DateTimeFormatOptions = { timeZone: "Africa/Johannesburg", day: "numeric", month: "long", year: "numeric" };

/** The steps this order goes through, in order, with whether each is done. */
function steps(order: ShopperOrder): { label: string; done: boolean }[] {
  const rank: Record<FulfilmentStatus, number> = { Unfulfilled: 0, ReadyForCollection: 1, Shipped: 1, Delivered: 2 };
  const at = rank[order.fulfilmentStatus];
  const collection = order.fulfilmentMethod === "Collection";
  return [
    { label: "Order placed", done: true },
    { label: collection ? "Ready for collection" : "On its way", done: at >= 1 },
    { label: collection ? "Collected" : "Delivered", done: at >= 2 },
  ];
}

/**
 * The shopper's order status page, opened from an order email or their account. The key in the link is what grants
 * access (no sign-in), so the page shows the order and its progress but no email address or street.
 */
export default async function OrderStatusPage({ params, searchParams }: PageProps<"/s/[store]/orders/[id]">) {
  const [{ store, id }, { key }] = await Promise.all([params, searchParams]);
  const order = typeof key === "string" && key ? await getOrderStatus(store, key) : null;

  if (!order || order.id !== id) {
    return (
      <main className="flex-1 max-w-xl mx-auto px-6 py-12 w-full">
        <h1 className="font-display text-2xl font-medium mb-3">Your order</h1>
        <p className="text-ink-muted mb-6">This order link isn&apos;t valid. Try opening it from your order email again.</p>
        <Link href={storePath(store, "/")} className="text-sm underline">
          Back to the shop
        </Link>
      </main>
    );
  }

  const cancelled = order.status === "Cancelled";
  const awaitingPayment = order.paymentStatus === "AwaitingPayment";

  return (
    <main className="flex-1 max-w-xl mx-auto px-6 py-12 w-full">
      <p className="text-sm text-ink-muted">
        Order {order.id.slice(0, 8)} · Placed {new Date(order.createdAt).toLocaleDateString("en-ZA", SA_TIME)}
      </p>
      <h1 className="font-display text-2xl font-medium mt-1 mb-6" data-testid="order-status-heading">
        {cancelled ? "This order was cancelled" : awaitingPayment ? "Waiting for payment" : order.fulfilmentLabel}
      </h1>

      {!cancelled && !awaitingPayment && (
        <ol className="flex flex-col gap-3 mb-8" aria-label="Order progress">
          {steps(order).map((step) => (
            <li key={step.label} className="flex items-center gap-3 text-sm">
              <span
                aria-hidden
                className={`h-3 w-3 rounded-full border ${step.done ? "bg-ink border-ink" : "border-border bg-surface"}`}
              />
              <span className={step.done ? "font-medium" : "text-ink-muted"}>
                {step.label}
                <span className="sr-only">{step.done ? " (done)" : " (not yet)"}</span>
              </span>
            </li>
          ))}
        </ol>
      )}

      {order.fulfilmentStatus === "Shipped" && (order.trackingNumber || order.trackingUrl) && (
        <section className="border border-border rounded-lg bg-surface p-4 mb-6 text-sm" data-testid="order-tracking">
          <h2 className="font-medium mb-1">Tracking</h2>
          {order.trackingNumber && <p>Tracking number: {order.trackingNumber}</p>}
          {order.trackingUrl && (
            <a href={order.trackingUrl} target="_blank" rel="noopener noreferrer" className="underline break-all">
              Track it with the courier
            </a>
          )}
        </section>
      )}

      <section className="text-sm mb-6">
        <h2 className="font-medium mb-1">{order.fulfilmentMethod === "Delivery" ? "Delivery" : "Collection"}</h2>
        <p className="text-ink-muted">
          {order.fulfilmentMethod === "Delivery"
            ? `To ${order.deliveryArea}. The store arranges delivery.`
            : "You collect this order. The store lets you know where and when."}
        </p>
        {order.note && <p className="text-ink-muted mt-1 whitespace-pre-line">Your note: {order.note}</p>}
      </section>

      <div className="divide-y divide-border border border-border rounded-lg bg-surface mb-4">
        {order.items.map((item) => (
          <div key={item.id} className="p-4 flex items-center gap-4 text-sm">
            <div className="flex-1">
              <p className="font-medium">{item.productName}</p>
              {item.selectedVariation && <p className="text-ink-muted">{item.selectedVariation}</p>}
            </div>
            <p className="text-ink-muted">x{item.quantity}</p>
            <p className="w-24 text-right font-medium">R{item.subtotal.toFixed(2)}</p>
          </div>
        ))}
      </div>
      <p className="flex justify-end gap-4 mb-8">
        <span className="text-ink-muted">Total</span>
        <span className="font-semibold">R{order.totalAmount.toFixed(2)}</span>
      </p>

      <Link href={storePath(store, "/products")} className="text-sm underline">
        Continue shopping
      </Link>
    </main>
  );
}
