"use client";

import { useActionState } from "react";
import { useStore } from "@/lib/use-store";
import { StoreContact } from "@/types/store-settings";
import { ContactFormState, updateStoreContactAction } from "./contact-actions";

const fields: {
  name: keyof StoreContact;
  label: string;
  type?: string;
  placeholder?: string;
  hint?: string;
  multiline?: boolean;
  maxLength: number;
}[] = [
  { name: "email", label: "Email", type: "email", placeholder: "hello@yourstore.co.za", maxLength: 320 },
  { name: "phone", label: "Phone", type: "tel", placeholder: "021 555 0123", maxLength: 30 },
  {
    name: "whatsApp",
    label: "WhatsApp",
    type: "tel",
    placeholder: "+27 82 123 4567",
    hint: "With the country code, so shoppers can tap to chat.",
    maxLength: 30,
  },
  { name: "address", label: "Address", hint: "Shown as you type it, line by line.", multiline: true, maxLength: 300 },
  { name: "instagramUrl", label: "Instagram", placeholder: "instagram.com/yourstore", maxLength: 300 },
  { name: "facebookUrl", label: "Facebook", placeholder: "facebook.com/yourstore", maxLength: 300 },
  { name: "tikTokUrl", label: "TikTok", placeholder: "tiktok.com/@yourstore", maxLength: 300 },
  { name: "youTubeUrl", label: "YouTube", placeholder: "youtube.com/@yourstore", maxLength: 300 },
];

export function StoreContactForm({ initial }: { initial: StoreContact }) {
  const store = useStore();
  const [state, formAction, pending] = useActionState<ContactFormState, FormData>(updateStoreContactAction.bind(null, store), {});
  const values = state.values ?? initial;
  // React resets a form after its action runs, and an already-mounted input doesn't pick up a new defaultValue, so
  // after a refused save the form is remounted (new key) to show what the owner had typed instead of blanks.

  return (
    <form key={state.attempt ?? 0} action={formAction} className="flex flex-col gap-4 max-w-lg">
      {fields.map((field) => (
        <label key={field.name} className="flex flex-col gap-1 text-sm">
          {field.label}
          {field.multiline ? (
            <textarea
              name={field.name}
              maxLength={field.maxLength}
              defaultValue={values[field.name] ?? ""}
              rows={3}
              className="border border-border rounded-lg px-3 py-2"
            />
          ) : (
            <input
              name={field.name}
              type={field.type ?? "text"}
              maxLength={field.maxLength}
              placeholder={field.placeholder}
              defaultValue={values[field.name] ?? ""}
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
        {pending ? "Saving…" : "Save contact details"}
      </button>
    </form>
  );
}
