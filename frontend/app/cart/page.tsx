"use client";

import Link from "next/link";
import { useCart } from "@/features/cart/CartContext";

export default function CartPage() {
  const { items, removeItem, updateQuantity, totalPrice } = useCart();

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
    </main>
  );
}
