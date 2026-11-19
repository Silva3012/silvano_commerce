import { BackLink } from "@/components/layout/BackLink";
import { requireAdminToken } from "@/features/admin/require-token";
import { getAdminOrder } from "@/features/admin/orders-api";
import { updateOrderStatusAction } from "@/features/admin/actions";
import { OrderStatusForm } from "@/features/admin/OrderStatusForm";
import { PaymentBadge } from "@/features/payments/PaymentBadge";
import { storePath } from "@/lib/store-path";

export default async function AdminOrderDetailPage({ params }: PageProps<"/s/[store]/admin/orders/[id]">) {
  const { store, id } = await params;
  const session = await requireAdminToken(store);
  const order = await getAdminOrder(session, id);

  return (
    <main className="max-w-3xl mx-auto px-8 py-12">
      <BackLink href={storePath(store, "/admin/orders")} label="Orders" />

      <h1 className="text-2xl font-semibold mb-2">Order {order.id}</h1>
      <p className="text-sm text-gray-500 mb-6">
        {order.customerName} &middot; {order.customerEmail} &middot;{" "}
        {new Date(order.createdAt).toLocaleString()}
      </p>
      <p className="flex items-center gap-2 text-sm mb-6">
        <span className="text-gray-500">Payment</span>
        <PaymentBadge paymentStatus={order.paymentStatus} status={order.status} />
        {order.paidAt && <span className="text-gray-500">{new Date(order.paidAt).toLocaleString()}</span>}
      </p>

      {order.fulfilment && (
        <section className="border rounded-lg p-4 mb-6 text-sm" data-testid="order-delivery">
          <h2 className="font-medium mb-1">{order.fulfilment.method === "Delivery" ? "Deliver to" : "Collection"}</h2>
          {order.fulfilment.address ? (
            <address className="not-italic text-gray-700">
              {[
                order.fulfilment.address.line1,
                order.fulfilment.address.line2,
                order.fulfilment.address.suburb,
                order.fulfilment.address.city,
                `${order.fulfilment.address.province} ${order.fulfilment.address.postalCode}`,
              ]
                .filter(Boolean)
                .map((line) => (
                  <span key={line} className="block">
                    {line}
                  </span>
                ))}
            </address>
          ) : (
            <p className="text-gray-700">The shopper will collect this order.</p>
          )}
          {order.fulfilment.note && (
            <p className="mt-2 whitespace-pre-line">
              <span className="text-gray-500">Note from the shopper: </span>
              {order.fulfilment.note}
            </p>
          )}
        </section>
      )}

      <div className="divide-y border rounded-lg mb-6">
        {order.items.map((item) => (
          <div key={item.id} className="p-4 flex items-center gap-4">
            <div className="flex-1">
              <p className="font-medium">{item.productName}</p>
              <p className="text-sm text-gray-500">{item.selectedVariation}</p>
            </div>
            <p className="text-sm text-gray-500">x{item.quantity}</p>
            <p className="w-24 text-right font-medium">R{item.subtotal.toFixed(2)}</p>
          </div>
        ))}
      </div>

      <div className="flex justify-end items-center gap-4 mb-8">
        <span className="text-gray-600">Total</span>
        <span className="text-xl font-semibold">R{order.totalAmount.toFixed(2)}</span>
      </div>

      <OrderStatusForm
        action={updateOrderStatusAction.bind(null, store, order.id)}
        currentStatus={order.status}
      />
    </main>
  );
}
