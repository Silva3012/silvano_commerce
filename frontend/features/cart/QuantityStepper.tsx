"use client";

import { useState } from "react";

/** Far above any real basket; the backend still checks stock at order time. */
export const MAX_QUANTITY = 999;

/**
 * − / number / + for one cart line. What the shopper types is kept as a draft and only saved when they leave the
 * box or press Enter, so clearing the box to type a new number never removes the line (only "Remove" does).
 * An empty or invalid entry puts the previous quantity back.
 */
export function QuantityStepper({
  quantity,
  label,
  onChange,
}: {
  quantity: number;
  /** The product, for screen readers: "Quantity of Linen Wrap Dress (Black / M)". */
  label: string;
  onChange: (quantity: number) => void;
}) {
  const [draft, setDraft] = useState<string | null>(null);

  function commit() {
    if (draft === null) return;
    const parsed = Number.parseInt(draft, 10);
    if (Number.isFinite(parsed) && parsed >= 1) {
      onChange(Math.min(parsed, MAX_QUANTITY));
    }
    setDraft(null);
  }

  const buttonClass =
    "flex h-11 w-11 shrink-0 items-center justify-center text-ink disabled:text-stone-foreground disabled:cursor-not-allowed hover:bg-stone focus-visible:outline-2 focus-visible:outline-offset-[-2px] focus-visible:outline-ink";

  return (
    <div className="inline-flex items-stretch rounded-lg border border-ink-muted/70 bg-surface overflow-hidden">
      <button
        type="button"
        aria-label={`Decrease quantity of ${label}`}
        disabled={quantity <= 1}
        onClick={() => onChange(quantity - 1)}
        className={buttonClass}
      >
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" aria-hidden="true">
          <path d="M5 12h14" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" />
        </svg>
      </button>
      <input
        type="number"
        inputMode="numeric"
        min={1}
        max={MAX_QUANTITY}
        aria-label={`Quantity of ${label}`}
        value={draft ?? String(quantity)}
        onChange={(e) => setDraft(e.target.value)}
        onBlur={commit}
        onKeyDown={(e) => {
          if (e.key === "Enter") {
            e.preventDefault();
            commit();
          } else if (e.key === "Escape") {
            setDraft(null);
          }
        }}
        className="w-12 border-x border-ink-muted/70 bg-transparent text-center text-base tabular-nums [appearance:textfield] [&::-webkit-inner-spin-button]:appearance-none [&::-webkit-outer-spin-button]:appearance-none focus-visible:outline-2 focus-visible:outline-offset-[-2px] focus-visible:outline-ink"
      />
      <button
        type="button"
        aria-label={`Increase quantity of ${label}`}
        disabled={quantity >= MAX_QUANTITY}
        onClick={() => onChange(quantity + 1)}
        className={buttonClass}
      >
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" aria-hidden="true">
          <path d="M12 5v14M5 12h14" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" />
        </svg>
      </button>
    </div>
  );
}
