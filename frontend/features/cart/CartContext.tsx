"use client";

import { createContext, useContext, useEffect, useRef, useState } from "react";
import { CartItem } from "@/types/cart";

// One cart per store: items (and their prices) only make sense in the store they came from.
function storageKey(store: string) {
  return `silvano-cart:${store}`;
}

interface CartContextValue {
  items: CartItem[];
  addItem: (item: CartItem) => void;
  removeItem: (productVariantId: string) => void;
  updateQuantity: (productVariantId: string, quantity: number) => void;
  clearCart: () => void;
  totalItems: number;
  totalPrice: number;
}

const CartContext = createContext<CartContextValue | null>(null);

function loadCart(store: string): CartItem[] {
  try {
    const raw = window.localStorage.getItem(storageKey(store));
    return raw ? (JSON.parse(raw) as CartItem[]) : [];
  } catch {
    return [];
  }
}

function saveCart(store: string, items: CartItem[]) {
  try {
    window.localStorage.setItem(storageKey(store), JSON.stringify(items));
  } catch {
    // ignore (private browsing, storage disabled, etc.)
  }
}

export function CartProvider({ store, children }: { store: string; children: React.ReactNode }) {
  const [items, setItems] = useState<CartItem[]>([]);
  const hasLoaded = useRef(false);

  useEffect(() => {
    // Can't use a lazy useState initializer instead: loadCart() touches window.localStorage,
    // which doesn't exist when this client component is executed during SSR - this has to
    // stay deferred to an effect, which only ever runs after mount on the client.
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setItems(loadCart(store));
    hasLoaded.current = true;
  }, [store]);

  useEffect(() => {
    if (hasLoaded.current) {
      saveCart(store, items);
    }
  }, [store, items]);

  function addItem(item: CartItem) {
    setItems((current) => {
      const existing = current.find((i) => i.productVariantId === item.productVariantId);
      if (existing) {
        return current.map((i) =>
          i.productVariantId === item.productVariantId
            ? { ...i, quantity: i.quantity + item.quantity }
            : i
        );
      }
      return [...current, item];
    });
  }

  function removeItem(productVariantId: string) {
    setItems((current) => current.filter((i) => i.productVariantId !== productVariantId));
  }

  // Never removes a line: a quantity below 1 (or not a number, e.g. from a cleared box) becomes 1. Removing is
  // always the shopper's explicit "Remove".
  function updateQuantity(productVariantId: string, requested: number) {
    const quantity = Number.isFinite(requested) ? Math.max(1, Math.floor(requested)) : 1;
    setItems((current) =>
      current.map((i) => (i.productVariantId === productVariantId ? { ...i, quantity } : i))
    );
  }

  function clearCart() {
    setItems([]);
  }

  const totalItems = items.reduce((sum, i) => sum + i.quantity, 0);
  const totalPrice = items.reduce((sum, i) => sum + i.unitPrice * i.quantity, 0);

  return (
    <CartContext.Provider value={{ items, addItem, removeItem, updateQuantity, clearCart, totalItems, totalPrice }}>
      {children}
    </CartContext.Provider>
  );
}

export function useCart(): CartContextValue {
  const context = useContext(CartContext);
  if (!context) {
    throw new Error("useCart must be used within a CartProvider");
  }
  return context;
}
