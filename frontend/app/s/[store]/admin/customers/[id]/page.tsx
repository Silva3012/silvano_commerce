import { displayPhone, whatsAppLink } from "@/lib/phone";
import Link from "next/link";
import { notFound } from "next/navigation";
import { BackLink } from "@/components/layout/BackLink";
import { getAdminCustomer } from "@/features/admin/customers-api";
import { requireAdminToken } from "@/features/admin/require-token";
import { PaymentBadge } from "@/features/payments/PaymentBadge";
import { storePath } from "@/lib/store-path";

function formatDate(value: string | null) {
  return value ? new Date(value).toLocaleDateString("en-ZA", { day: "numeric", month: "long", year: "numeric" }) : null;
}

/** One customer: their details, marketing consent and every order they've placed. */
export default async function AdminCustomerPage({ params }: PageProps<"/s/[store]/admin/customers/[id]">) {
  const { store, id } = await params;
  const session = await requireAdminToken(store);
  const detail = await getAdminCustomer(session, id);
  if (!detail) notFound();
  const { customer, orders } = detail;

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href={storePath(store, "/admin/customers")} label="Customers" />
      <h1 className="font-display text-2xl font-medium">{customer.name}</h1>
      <p className="text-sm text-ink-muted mb-6 break-all">
        {customer.email}
        {customer.phone && (
          <>
            {" · "}
            <a href={whatsAppLink(customer.phone)} target="_blank" rel="noopener noreferrer" className="underline">
              {displayPhone(customer.phone)} on WhatsApp
            </a>
          </>
        )}
      </p>

      <dl className="grid grid-cols-2 sm:grid-cols-4 gap-4 mb-10 text-sm">
        <div className="border border-border rounded-lg bg-surface p-3">
          <dt className="text-ink-muted">Orders</dt>
          <dd className="text-lg font-medium">{customer.orderCount}</dd>
        </div>
        <div className="border border-border rounded-lg bg-surface p-3">
          <dt className="text-ink-muted">Spent</dt>
          <dd className="text-lg font-medium">R{customer.totalSpent.toFixed(2)}</dd>
        </div>
        <div className="border border-border rounded-lg bg-surface p-3">
          <dt className="text-ink-muted">Account</dt>
          <dd className="text-lg font-medium">{customer.hasAccount ? "Yes" : "Guest"}</dd>
        </div>
        <div className="border border-border rounded-lg bg-surface p-3">
          <dt className="text-ink-muted">Marketing</dt>
          <dd className="font-medium">
            {customer.marketingConsentAt ? (
              <span className="text-success-text">Agreed {formatDate(customer.marketingConsentAt)}</span>
            ) : customer.marketingConsentWithdrawnAt ? (
              <span>Unsubscribed {formatDate(customer.marketingConsentWithdrawnAt)}</span>
            ) : (
              <span className="text-ink-muted">Not agreed</span>
            )}
          </dd>
        </div>
      </dl>

      <h2 className="font-medium mb-3">Orders</h2>
      <div className="divide-y divide-border border border-border rounded-lg bg-surface">
        {orders.length === 0 && <p className="p-4 text-sm text-ink-muted">No orders yet.</p>}
        {orders.map((order) => (
          <Link
            key={order.id}
            href={storePath(store, `/admin/orders/${order.id}`)}
            className="p-4 flex flex-wrap items-center gap-4 hover:bg-stone/40"
          >
            <div className="flex-1 min-w-[200px]">
              <p className="text-sm text-ink-muted">
                {formatDate(order.createdAt)} · Order {order.id.slice(0, 8)}
              </p>
              <p className="text-sm">{order.items.map((item) => `${item.quantity} × ${item.productName}`).join(", ")}</p>
            </div>
            <PaymentBadge paymentStatus={order.paymentStatus} status={order.status} />
            <span className="text-xs border border-border rounded px-1.5 py-0.5">{order.status}</span>
            <p className="font-medium w-24 text-right">R{order.totalAmount.toFixed(2)}</p>
          </Link>
        ))}
      </div>
    </main>
  );
}
