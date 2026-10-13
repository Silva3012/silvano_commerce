"use client";

import { useState } from "react";
import Link from "next/link";
import { useCart } from "@/features/cart/CartContext";
import { createOrder } from "@/features/orders/api";
import { Order } from "@/types/order";

export default function CartPage() {
  const { items, removeItem, updateQuantity, clearCart, totalPrice } = useCart();
  const [checkingOut, setCheckingOut] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [confirmedOrder, setConfirmedOrder] = useState<Order | null>(null);
  const [customerName, setCustomerName] = useState("");
  const [customerEmail, setCustomerEmail] = useState("");

  async function handleCheckout(e: React.FormEvent) {
    e.preventDefault();
    setSubmitting(true);
    setError(null);

    try {
      const order = await createOrder({
        customerName,
        customerEmail,
        items: items.map((item) => ({
          productVariantId: item.productVariantId,
          quantity: item.quantity,
        })),
      });
      setConfirmedOrder(order);
      clearCart();
    } catch (err) {
      setError(err instanceof Error ? err.message.replace(/^API error \d+: /, "") : "Something went wrong.");
    } finally {
      setSubmitting(false);
    }
  }

  if (confirmedOrder) {
    return (
      <main className="max-w-3xl mx-auto p-8">
        <h1 className="text-2xl font-semibold mb-2">Order confirmed</h1>
        <p className="text-sm text-gray-500 mb-6">
          Order {confirmedOrder.id} &middot; Status: {confirmedOrder.status}
        </p>

        <div className="divide-y border rounded-lg">
          {confirmedOrder.items.map((item) => (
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

        <div className="mt-6 flex justify-end items-center gap-4">
          <span className="text-gray-600">Total</span>
          <span className="text-xl font-semibold">R{confirmedOrder.totalAmount.toFixed(2)}</span>
        </div>

        <Link href="/products" className="inline-block mt-6 text-sm underline">
          Continue shopping
        </Link>
      </main>
    );
  }

  if (items.length === 0) {
    return (
      <main className="max-w-3xl mx-auto p-8">
        <h1 className="text-2xl font-semibold mb-4">Cart</h1>
        <p className="text-gray-500">Your cart is empty.</p>
        <Link href="/products" className="inline-block mt-4 text-sm underline">
          Browse products
        </Link>
      </main>
    );
  }

  return (
    <main className="max-w-3xl mx-auto p-8">
      <h1 className="text-2xl font-semibold mb-6">Cart</h1>

      <div className="divide-y border rounded-lg">
        {items.map((item) => (
          <div key={item.productVariantId} className="p-4 flex items-center gap-4">
            <div className="flex-1">
              <Link href={`/products/${item.productId}`} className="font-medium hover:underline">
                {item.productName}
              </Link>
              <p className="text-sm text-gray-500">{item.selectedVariation}</p>
              <p className="text-sm text-gray-500">R{item.unitPrice.toFixed(2)} each</p>
            </div>
            <input
              type="number"
              min={1}
              value={item.quantity}
              onChange={(e) => updateQuantity(item.productVariantId, Number(e.target.value))}
              className="w-16 border rounded-md px-2 py-1 text-sm text-center"
            />
            <p className="w-24 text-right font-medium">R{(item.unitPrice * item.quantity).toFixed(2)}</p>
            <button
              type="button"
              onClick={() => removeItem(item.productVariantId)}
              className="text-sm text-gray-500 hover:text-red-600"
            >
              Remove
            </button>
          </div>
        ))}
      </div>

      <div className="mt-6 flex justify-end items-center gap-4">
        <span className="text-gray-600">Total</span>
        <span className="text-xl font-semibold">R{totalPrice.toFixed(2)}</span>
      </div>

      {!checkingOut ? (
        <div className="mt-6 flex justify-end">
          <button
            type="button"
            onClick={() => setCheckingOut(true)}
            className="border rounded-md px-4 py-2 text-sm hover:border-gray-400"
          >
            Checkout
          </button>
        </div>
      ) : (
        <form onSubmit={handleCheckout} className="mt-6 border rounded-lg p-4 space-y-3">
          <h2 className="font-medium">Your details</h2>
          <div>
            <label htmlFor="customerName" className="block text-sm text-gray-600 mb-1">
              Name
            </label>
            <input
              id="customerName"
              type="text"
              required
              value={customerName}
              onChange={(e) => setCustomerName(e.target.value)}
              className="w-full border rounded-md px-3 py-2 text-sm"
            />
          </div>
          <div>
            <label htmlFor="customerEmail" className="block text-sm text-gray-600 mb-1">
              Email
            </label>
            <input
              id="customerEmail"
              type="email"
              required
              value={customerEmail}
              onChange={(e) => setCustomerEmail(e.target.value)}
              className="w-full border rounded-md px-3 py-2 text-sm"
            />
          </div>
          {error && <p className="text-sm text-red-600">{error}</p>}
          <button
            type="submit"
            disabled={submitting}
            className="border rounded-md px-4 py-2 text-sm disabled:opacity-40 hover:border-gray-400"
          >
            {submitting ? "Placing order..." : "Place order"}
          </button>
        </form>
      )}
    </main>
  );
}
