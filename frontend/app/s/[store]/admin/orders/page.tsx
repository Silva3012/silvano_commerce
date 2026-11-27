import Link from "next/link";
import { BackLink } from "@/components/layout/BackLink";
import { requireAdminToken } from "@/features/admin/require-token";
import { getAdminOrders, getSalesSummary } from "@/features/admin/orders-api";
import { PaymentBadge } from "@/features/payments/PaymentBadge";
import { fulfilmentLabel } from "@/features/orders/fulfilment-label";
import { storePath } from "@/lib/store-path";

export default async function AdminOrdersPage({ params }: PageProps<"/s/[store]/admin/orders">) {
  const { store } = await params;
  const session = await requireAdminToken(store);
  const [orders, summary] = await Promise.all([getAdminOrders(session), getSalesSummary(session)]);
  const channels = Object.entries(summary.ordersByChannel).filter(([, count]) => count > 0);

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href={storePath(store, "/admin")} label="Admin" />
      <h1 className="text-2xl font-semibold mb-6">Orders</h1>

      {channels.length > 0 && (
        <section className="mb-8" data-testid="sales-by-channel">
          <h2 className="font-medium mb-1">Where orders come from</h2>
          <p className="text-xs text-gray-500 mb-3">
            Completed sales (not cancelled or unpaid), by the link the shopper followed. Share tagged links from a product
            or drop page.
          </p>
          <table className="text-sm w-full max-w-md">
            <thead>
              <tr className="text-left text-gray-500">
                <th className="font-normal pb-1">Channel</th>
                <th className="font-normal pb-1 text-right">Orders</th>
                <th className="font-normal pb-1 text-right">Revenue</th>
              </tr>
            </thead>
            <tbody>
              {channels.map(([channel, count]) => (
                <tr key={channel} className="border-t">
                  <td className="py-1">{channel}</td>
                  <td className="py-1 text-right">{count}</td>
                  <td className="py-1 text-right">R{(summary.revenueByChannel[channel as keyof typeof summary.revenueByChannel] ?? 0).toFixed(2)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>
      )}

      <div className="divide-y border rounded-lg">
        {orders.length === 0 && <p className="p-4 text-sm text-gray-500">No orders yet.</p>}
        {orders.map((order) => (
          <Link
            key={order.id}
            href={storePath(store, `/admin/orders/${order.id}`)}
            className="p-4 flex items-center gap-4 hover:bg-gray-50"
          >
            <div className="flex-1">
              <p className="font-medium">{order.customerName}</p>
              <p className="text-sm text-gray-500">{order.customerEmail}</p>
            </div>
            {order.channel !== "Web" && (
              <span className="text-xs text-gray-600 border rounded px-1.5 py-0.5">{order.channel}</span>
            )}
            <PaymentBadge paymentStatus={order.paymentStatus} status={order.status} provider={order.paymentProvider} />
            {order.fulfilment && (
              <span className="text-xs text-gray-600 border rounded px-1.5 py-0.5">
                {order.fulfilment.method === "Delivery" ? "Deliver" : "Collect"}
              </span>
            )}
            {order.status !== "Cancelled" && (
              <span className="text-xs text-gray-600 border rounded px-1.5 py-0.5">
                {fulfilmentLabel(order.fulfilmentStatus, order.fulfilment?.method)}
              </span>
            )}
            <span className="text-xs border rounded px-1.5 py-0.5">{order.status}</span>
            <p className="text-sm text-gray-500 w-32">
              {new Date(order.createdAt).toLocaleDateString()}
            </p>
            <p className="font-medium w-24 text-right">R{order.totalAmount.toFixed(2)}</p>
          </Link>
        ))}
      </div>
    </main>
  );
}
