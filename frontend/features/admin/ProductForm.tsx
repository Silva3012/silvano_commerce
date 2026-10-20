"use client";

import { useActionState } from "react";
import { FormState } from "./actions";
import { Category } from "@/types/category";
import { Product } from "@/types/product";

export function ProductForm({
  action,
  categories,
  initial,
}: {
  action: (prevState: FormState, formData: FormData) => Promise<FormState>;
  categories: Category[];
  initial?: Product;
}) {
  const [state, formAction, pending] = useActionState<FormState, FormData>(action, {});

  return (
    <form action={formAction} className="flex flex-col gap-4 max-w-lg">
      <label className="flex flex-col gap-1 text-sm">
        Name
        <input
          name="name"
          type="text"
          required
          defaultValue={initial?.name}
          className="border rounded px-3 py-2"
        />
      </label>
      <label className="flex flex-col gap-1 text-sm">
        Description
        <textarea
          name="description"
          defaultValue={initial?.description ?? ""}
          className="border rounded px-3 py-2"
        />
      </label>
      <label className="flex flex-col gap-1 text-sm">
        Category
        <select
          name="categoryId"
          required
          defaultValue={initial?.categoryId ?? ""}
          className="border rounded px-3 py-2"
        >
          <option value="" disabled>
            Select a category
          </option>
          {categories.map((category) => (
            <option key={category.id} value={category.id}>
              {category.name}
            </option>
          ))}
        </select>
      </label>
      <label className="flex flex-col gap-1 text-sm">
        Base price (R)
        <input
          name="basePrice"
          type="number"
          step="0.01"
          min="0"
          required
          defaultValue={initial?.basePrice}
          className="border rounded px-3 py-2"
        />
      </label>
      {state.error && (
        <p role="alert" className="text-sm text-red-600">
          {state.error}
        </p>
      )}
      <button
        type="submit"
        disabled={pending}
        className="bg-black text-white rounded px-4 py-2 disabled:opacity-50 w-fit"
      >
        {pending ? "Saving…" : "Save"}
      </button>
    </form>
  );
}
