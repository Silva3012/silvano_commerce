"use client";

import { useEffect, useState } from "react";
import { ProductVariant } from "@/types/product";
import { useCart } from "@/features/cart/CartContext";

function variantLabel(variant: ProductVariant): string {
  return [variant.length, variant.colour, variant.texture].filter(Boolean).join(" / ") || variant.sku;
}

function stockLabel(quantity: number): string {
  if (quantity === 0) return "Out of stock";
  if (quantity <= 5) return `Only ${quantity} left in stock`;
  return "In stock";
}

export function VariantSelector({
  productId,
  productName,
  variants,
  fallbackPrice,
}: {
  productId: string;
  productName: string;
  variants: ProductVariant[];
  fallbackPrice: number;
}) {
  const { addItem } = useCart();
  const [selectedId, setSelectedId] = useState<string | null>(variants[0]?.id ?? null);
  const [added, setAdded] = useState(false);

  useEffect(() => {
    setAdded(false);
  }, [selectedId]);

  if (variants.length === 0) {
    return <p className="text-xl mt-6 font-medium">R{fallbackPrice.toFixed(2)}</p>;
  }

  const selected = variants.find((variant) => variant.id === selectedId) ?? variants[0];
  const outOfStock = selected.stockQuantity === 0;

  function handleAddToCart() {
    addItem({
      productId,
      productVariantId: selected.id,
      productName,
      selectedVariation: variantLabel(selected),
      unitPrice: selected.price,
      quantity: 1,
    });
    setAdded(true);
  }

  return (
    <div className="mt-6">
      <div className="flex flex-wrap gap-2">
        {variants.map((variant) => (
          <button
            key={variant.id}
            type="button"
            onClick={() => setSelectedId(variant.id)}
            className={`border rounded-md px-3 py-1.5 text-sm transition-colors ${
              variant.id === selected.id
                ? "border-black bg-black text-white"
                : "border-gray-300 hover:border-gray-400"
            }`}
          >
            {variantLabel(variant)}
          </button>
        ))}
      </div>
      <p className="text-xl mt-4 font-medium">R{selected.price.toFixed(2)}</p>
      <p className="text-sm mt-1 text-gray-500">{stockLabel(selected.stockQuantity)}</p>
      <button
        type="button"
        onClick={handleAddToCart}
        disabled={outOfStock}
        className="mt-4 border rounded-md px-4 py-2 text-sm disabled:opacity-40 disabled:cursor-not-allowed hover:border-gray-400"
      >
        {added ? "Added to cart" : "Add to cart"}
      </button>
    </div>
  );
}
