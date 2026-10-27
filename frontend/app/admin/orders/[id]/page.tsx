import Link from "next/link";
import { requireAdminToken } from "@/features/admin/require-token";
import { getAdminOrder } from "@/features/admin/orders-api";
import { updateOrderStatusAction } from "@/features/admin/actions";
import { OrderStatusForm } from "@/features/admin/OrderStatusForm";

export default async function AdminOrderDetailPage({ params }: PageProps<"/admin/orders/[id]">) {
  const { id } = await params;
  const token = await requireAdminToken();
  const order = await getAdminOrder(token, id);

  return (
    <main className="max-w-3xl mx-auto px-8 py-12">
      <Link href="/admin/orders" className="text-sm text-gray-500 hover:underline">
        ← Back to orders
      </Link>

      <h1 className="text-2xl font-semibold mt-4 mb-2">Order {order.id}</h1>
      <p className="text-sm text-gray-500 mb-6">
        {order.customerName} &middot; {order.customerEmail} &middot;{" "}
        {new Date(order.createdAt).toLocaleString()}
      </p>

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
        action={updateOrderStatusAction.bind(null, order.id)}
        currentStatus={order.status}
      />
    </main>
  );
}
