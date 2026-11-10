"use client";

import { useState } from "react";
import { ProductVariant } from "@/types/product";
import { useCart } from "@/features/cart/CartContext";

function variantLabel(variant: ProductVariant): string {
  return [variant.length, variant.colour, variant.texture, variant.size].filter(Boolean).join(" / ") || variant.sku;
}

function stockLabel(quantity: number): string {
  if (quantity === 0) return "Out of stock";
  if (quantity <= 5) return `Only ${quantity} left in stock`;
  return "In stock";
}

function stockDotColor(quantity: number): string {
  if (quantity === 0) return "bg-neutral-text";
  if (quantity <= 5) return "bg-warning-text";
  return "bg-success-text";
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
  // Which variant's "Added to cart" confirmation is showing, derived against the current
  // selection each render - resets itself the moment a different variant is picked, with no
  // effect needed.
  const [addedVariantId, setAddedVariantId] = useState<string | null>(null);

  if (variants.length === 0) {
    return <p className="text-2xl mt-2 font-semibold">R{fallbackPrice.toFixed(2)}</p>;
  }

  const selected = variants.find((variant) => variant.id === selectedId) ?? variants[0];
  const outOfStock = selected.stockQuantity === 0;
  const added = addedVariantId === selected.id;

  function handleAddToCart() {
    addItem({
      productId,
      productVariantId: selected.id,
      productName,
      selectedVariation: variantLabel(selected),
      unitPrice: selected.price,
      quantity: 1,
    });
    setAddedVariantId(selected.id);
  }

  return (
    <div className="flex flex-col gap-5 mt-1">
      <span className="text-2xl font-semibold">R{selected.price.toFixed(2)}</span>

      <div className="flex flex-wrap gap-2.5">
        {variants.map((variant) => (
          <button
            key={variant.id}
            type="button"
            onClick={() => setSelectedId(variant.id)}
            className={`rounded-lg px-4 py-2 text-sm font-semibold ${
              variant.id === selected.id
                ? "bg-ink text-white border border-ink"
                : "border border-border text-ink"
            }`}
          >
            {variantLabel(variant)}
          </button>
        ))}
      </div>

      <div className="flex items-center gap-2 text-sm">
        <span className={`w-2 h-2 rounded-full ${stockDotColor(selected.stockQuantity)}`} />
        <span>{stockLabel(selected.stockQuantity)}</span>
      </div>

      <button
        type="button"
        onClick={handleAddToCart}
        disabled={outOfStock}
        className="rounded-lg px-6 py-3.5 text-[15px] font-semibold bg-ink text-white disabled:opacity-40 disabled:cursor-not-allowed w-fit"
      >
        {added ? "Added to cart" : "Add to cart"}
      </button>
    </div>
  );
}
