"use client";

import { useStore } from "@/lib/use-store";
import { useActionState } from "react";
import { FormState, createCategoryAction } from "./actions";

export function CategoryForm() {
  const store = useStore();
  const [state, formAction, pending] = useActionState<FormState, FormData>(createCategoryAction.bind(null, store), {});

  return (
    <form action={formAction} className="flex flex-wrap items-end gap-3">
      <label className="flex flex-col gap-1 text-xs">
        Name
        <input name="name" type="text" required className="border rounded px-2 py-1 text-sm w-40" />
      </label>
      <label className="flex flex-col gap-1 text-xs">
        Description
        <input name="description" type="text" className="border rounded px-2 py-1 text-sm w-64" />
      </label>
      <button
        type="submit"
        disabled={pending}
        className="border rounded px-3 py-1.5 text-sm disabled:opacity-50 hover:border-gray-400"
      >
        {pending ? "Saving…" : "Add category"}
      </button>
      {state.error && <p className="text-sm text-red-600 w-full">{state.error}</p>}
    </form>
  );
}
