"use client";

import { useStore } from "@/lib/use-store";
import { useActionState } from "react";
import { FormState, updateStoreSettingsAction } from "./actions";
import { StoreSettingsText } from "@/types/store-settings";

const fields: { name: keyof StoreSettingsText; label: string; hint?: string; multiline?: boolean; maxLength: number }[] = [
  { name: "storeName", label: "Store name", hint: "Shown in the header and browser tab.", maxLength: 100 },
  { name: "heroEyebrow", label: "Homepage eyebrow", hint: "The small line above the headline.", maxLength: 100 },
  { name: "heroHeadline", label: "Homepage headline", maxLength: 200 },
  { name: "heroSubtext", label: "Homepage subtext", hint: "Also used as the site's search-engine description.", multiline: true, maxLength: 500 },
  { name: "searchPlaceholder", label: "Search box placeholder", maxLength: 200 },
  {
    name: "businessDescription",
    label: "Business description (for the AI)",
    hint: "Completes the sentence \"…the product catalogue of ___\" — e.g. \"an artisan bakery\". Used by AI search, recommendations, and the admin assistant.",
    multiline: true,
    maxLength: 500,
  },
];

export function StoreSettingsForm({ initial }: { initial: StoreSettingsText }) {
  const store = useStore();
  const [state, formAction, pending] = useActionState<FormState, FormData>(updateStoreSettingsAction.bind(null, store), {});

  return (
    <form action={formAction} className="flex flex-col gap-4 max-w-lg">
      {fields.map((field) => (
        <label key={field.name} className="flex flex-col gap-1 text-sm">
          {field.label}
          {field.multiline ? (
            <textarea
              name={field.name}
              required
              maxLength={field.maxLength}
              defaultValue={initial[field.name]}
              rows={3}
              className="border border-border rounded-lg px-3 py-2"
            />
          ) : (
            <input
              name={field.name}
              type="text"
              required
              maxLength={field.maxLength}
              defaultValue={initial[field.name]}
              className="border border-border rounded-lg px-3 py-2"
            />
          )}
          {field.hint && <span className="text-xs text-ink-muted">{field.hint}</span>}
        </label>
      ))}
      {state.error && (
        <p role="alert" className="text-sm text-red-600">
          {state.error}
        </p>
      )}
      <button
        type="submit"
        disabled={pending}
        className="bg-ink text-white rounded-lg px-4 py-2 font-semibold disabled:opacity-50 w-fit"
      >
        {pending ? "Saving…" : "Save settings"}
      </button>
    </form>
  );
}
