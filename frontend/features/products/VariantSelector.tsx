"use client";

import { useState } from "react";
import { ProductVariant } from "@/types/product";

function variantLabel(variant: ProductVariant): string {
  return [variant.length, variant.colour, variant.texture].filter(Boolean).join(" / ") || variant.sku;
}

function stockLabel(quantity: number): string {
  if (quantity === 0) return "Out of stock";
  if (quantity <= 5) return `Only ${quantity} left in stock`;
  return "In stock";
}

export function VariantSelector({
  variants,
  fallbackPrice,
}: {
  variants: ProductVariant[];
  fallbackPrice: number;
}) {
  const [selectedId, setSelectedId] = useState<string | null>(variants[0]?.id ?? null);

  if (variants.length === 0) {
    return <p className="text-xl mt-6 font-medium">R{fallbackPrice.toFixed(2)}</p>;
  }

  const selected = variants.find((variant) => variant.id === selectedId) ?? variants[0];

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
    </div>
  );
}
