"use server";

import { redirect } from "next/navigation";
import { requireOwner } from "@/features/auth/session";
import { apiErrorMessage } from "@/lib/api-error";
import { storePath } from "@/lib/store-path";
import { updateHomepage } from "./store-settings-api";

export interface HomepageFormState {
  error?: string;
}

export async function updateHomepageAction(store: string, _prev: HomepageFormState, formData: FormData): Promise<HomepageFormState> {
  const session = await requireOwner(store);

  let sections: string[] = [];
  try {
    const parsed: unknown = JSON.parse(String(formData.get("sections") ?? "[]"));
    if (Array.isArray(parsed)) sections = parsed.map(String);
  } catch {
    return { error: "Couldn't read the section list. Please try again." };
  }

  try {
    await updateHomepage(session, {
      homepageSections: sections,
      spotlightProductId: String(formData.get("spotlightProductId") ?? "") || null,
      heroProductId: String(formData.get("heroProductId") ?? "") || null,
      dropsLabel: String(formData.get("dropsLabel") ?? ""),
    });
  } catch (err) {
    return { error: apiErrorMessage(err) };
  }
  redirect(storePath(store, "/admin/settings?layoutSaved=1#homepage-layout"));
}
