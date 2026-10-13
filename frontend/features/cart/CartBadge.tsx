"use client";

import { useCart } from "@/features/cart/CartContext";

export function CartBadge() {
  const { totalItems } = useCart();

  if (totalItems === 0) {
    return null;
  }

  return (
    <span className="ml-1 inline-flex items-center justify-center rounded-full bg-black text-white text-xs h-5 min-w-5 px-1">
      {totalItems}
    </span>
  );
}
