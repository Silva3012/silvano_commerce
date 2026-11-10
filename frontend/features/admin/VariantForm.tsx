"use client";

import { useActionState } from "react";
import { FormState } from "./actions";
import { ProductVariant } from "@/types/product";

export function VariantForm({
  action,
  initial,
}: {
  action: (prevState: FormState, formData: FormData) => Promise<FormState>;
  initial?: ProductVariant;
}) {
  const [state, formAction, pending] = useActionState<FormState, FormData>(action, {});

  return (
    <form action={formAction} className="flex flex-wrap items-end gap-3">
      <label className="flex flex-col gap-1 text-xs">
        SKU
        <input
          name="sku"
          type="text"
          required
          defaultValue={initial?.sku}
          className="border rounded px-2 py-1 text-sm w-28"
        />
      </label>
      <label className="flex flex-col gap-1 text-xs">
        Length
        <input
          name="length"
          type="text"
          defaultValue={initial?.length ?? ""}
          className="border rounded px-2 py-1 text-sm w-20"
        />
      </label>
      <label className="flex flex-col gap-1 text-xs">
        Colour
        <input
          name="colour"
          type="text"
          defaultValue={initial?.colour ?? ""}
          className="border rounded px-2 py-1 text-sm w-28"
        />
      </label>
      <label className="flex flex-col gap-1 text-xs">
        Texture
        <input
          name="texture"
          type="text"
          defaultValue={initial?.texture ?? ""}
          className="border rounded px-2 py-1 text-sm w-28"
        />
      </label>
      <label className="flex flex-col gap-1 text-xs">
        Size
        <input
          name="size"
          type="text"
          defaultValue={initial?.size ?? ""}
          placeholder="e.g. M, 10"
          className="border rounded px-2 py-1 text-sm w-20"
        />
      </label>
      <label className="flex flex-col gap-1 text-xs">
        Price (R)
        <input
          name="price"
          type="number"
          step="0.01"
          min="0"
          required
          defaultValue={initial?.price}
          className="border rounded px-2 py-1 text-sm w-24"
        />
      </label>
      <button
        type="submit"
        disabled={pending}
        className="border rounded px-3 py-1.5 text-sm disabled:opacity-50 hover:border-gray-400"
      >
        {pending ? "Saving…" : initial ? "Update" : "Add"}
      </button>
      {state.error && <p className="text-sm text-red-600 w-full">{state.error}</p>}
    </form>
  );
}
