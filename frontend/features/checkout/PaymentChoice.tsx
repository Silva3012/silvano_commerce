"use client";

import { PaymentMethodOption } from "@/types/payments";

/** "How would you like to pay?" when the store has more than one gateway connected. Renders nothing otherwise. */
export function PaymentChoice({
  methods,
  value,
  onChange,
}: {
  methods: PaymentMethodOption[];
  value: string | null;
  onChange: (provider: string) => void;
}) {
  if (methods.length < 2) return null;

  return (
    <fieldset className="flex flex-col gap-2">
      <legend className="text-sm font-medium mb-1">How would you like to pay?</legend>
      {methods.map((method) => (
        <label
          key={method.provider}
          className="flex min-h-11 items-center gap-3 border border-border rounded-lg px-3 py-2 text-sm cursor-pointer has-[:checked]:border-ink"
        >
          <input
            type="radio"
            name="paymentProvider"
            value={method.provider}
            checked={value === method.provider}
            onChange={() => onChange(method.provider)}
          />
          {method.displayName}
        </label>
      ))}
    </fieldset>
  );
}
