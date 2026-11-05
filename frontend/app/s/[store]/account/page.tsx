import Link from "next/link";
import { customerLogoutAction } from "@/features/account/actions";
import { requireCustomer } from "@/features/account/session";
import { apiFetch } from "@/lib/api-client";
import { storePath } from "@/lib/store-path";
import { Order } from "@/types/order";

export default async function AccountPage({ params }: PageProps<"/s/[store]/account">) {
  const { store } = await params;
  const customer = await requireCustomer(store);
  const orders = await apiFetch<Order[]>(store, "/api/account/orders", {
    headers: { Authorization: `Bearer ${customer.token}` },
  });

  return (
    <main className="flex-1 max-w-6xl mx-auto px-6 md:px-12 py-12 w-full">
      <div className="flex flex-wrap items-end justify-between gap-4 mb-8">
        <div>
          <h1 className="font-display text-2xl font-medium">Hi, {customer.name}</h1>
          <p className="text-sm text-ink-muted">{customer.email}</p>
        </div>
        <form action={customerLogoutAction.bind(null, store)}>
          <button type="submit" className="text-sm text-ink-muted hover:text-accent">
            Sign out
          </button>
        </form>
      </div>

      <h2 className="font-medium mb-3">Your orders</h2>
      {orders.length === 0 ? (
        <p className="text-sm text-ink-muted">
          No orders yet.{" "}
          <Link href={storePath(store, "/products")} className="font-medium text-ink hover:text-accent">
            Start shopping
          </Link>
        </p>
      ) : (
        <div className="divide-y border border-border rounded-lg bg-surface">
          {orders.map((order) => (
            <div key={order.id} className="p-4 flex flex-col gap-2">
              <div className="flex flex-wrap items-center gap-4">
                <p className="flex-1 text-sm text-ink-muted">
                  {new Date(order.createdAt).toLocaleDateString()} · Order {order.id.slice(0, 8)}
                </p>
                <span className="text-xs border border-border rounded px-1.5 py-0.5">{order.status}</span>
                <p className="font-medium w-24 text-right">R{order.totalAmount.toFixed(2)}</p>
              </div>
              <ul className="text-sm text-ink-muted">
                {order.items.map((item) => (
                  <li key={item.id}>
                    {item.quantity} × {item.productName}
                    {item.selectedVariation && ` (${item.selectedVariation})`}
                  </li>
                ))}
              </ul>
            </div>
          ))}
        </div>
      )}
    </main>
  );
}
