import { PaymentStatus } from "@/types/payments";

/**
 * An order's payment state for the store admin. A cancelled order that was paid anyway (the shopper paid after it
 * expired) needs a refund in PayFast, so it's called out.
 */
export function PaymentBadge({ paymentStatus, status }: { paymentStatus: PaymentStatus; status: string }) {
  if (paymentStatus === "Paid" && status === "Cancelled") {
    return (
      <span className="text-xs rounded px-1.5 py-0.5 bg-warning-bg text-warning-text font-medium">
        Paid after cancelling: refund in PayFast
      </span>
    );
  }
  if (paymentStatus === "Paid") {
    return <span className="text-xs rounded px-1.5 py-0.5 bg-success-bg text-success-text font-medium">Paid (sandbox)</span>;
  }
  if (paymentStatus === "AwaitingPayment") {
    return (
      <span className="text-xs border border-border rounded px-1.5 py-0.5 text-ink-muted">
        {status === "Cancelled" ? "Not paid" : "Awaiting payment"}
      </span>
    );
  }
  return <span className="text-xs border border-border rounded px-1.5 py-0.5 text-ink-muted">Test order</span>;
}
