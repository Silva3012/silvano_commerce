"use server";

import { redirect } from "next/navigation";
import { requireOwner } from "@/features/auth/session";
import { apiErrorMessage } from "@/lib/api-error";
import { storePath } from "@/lib/store-path";
import { StoreContact } from "@/types/store-settings";
import { updateStoreContact } from "./store-settings-api";

export interface ContactFormState {
  error?: string;
  /** What was submitted, so a refused save doesn't wipe the owner's other entries (React resets the form after an action). */
  values?: StoreContact;
  /** Changes on every refused save, so the form remounts and shows `values` (see StoreContactForm). */
  attempt?: number;
}

const fields: (keyof StoreContact)[] = [
  "email", "phone", "whatsApp", "address", "instagramUrl", "facebookUrl", "tikTokUrl", "youTubeUrl",
];

export async function updateStoreContactAction(store: string, _prev: ContactFormState, formData: FormData): Promise<ContactFormState> {
  const session = await requireOwner(store);
  const contact = Object.fromEntries(
    fields.map((name) => [name, String(formData.get(name) ?? "").trim() || null]),
  ) as unknown as StoreContact;

  try {
    await updateStoreContact(session, contact);
  } catch (err) {
    return { error: apiErrorMessage(err), values: contact, attempt: (_prev.attempt ?? 0) + 1 };
  }
  redirect(storePath(store, "/admin/settings?contactSaved=1#contact"));
}
