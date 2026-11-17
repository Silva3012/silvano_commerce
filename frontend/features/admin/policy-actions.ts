"use server";

import { redirect } from "next/navigation";
import { requireOwner } from "@/features/auth/session";
import { apiErrorMessage } from "@/lib/api-error";
import { storePath } from "@/lib/store-path";
import { isStorePolicyKind, StorePolicyKind } from "@/types/store-policy";
import { deleteStorePolicy, getStorePolicyTemplate, saveStorePolicy } from "./policies-api";

export interface PolicyFormState {
  error?: string;
}

export async function savePolicyAction(
  store: string,
  kind: StorePolicyKind,
  _prev: PolicyFormState,
  formData: FormData,
): Promise<PolicyFormState> {
  const session = await requireOwner(store);
  try {
    await saveStorePolicy(session, kind, String(formData.get("body") ?? ""));
  } catch (err) {
    return { error: apiErrorMessage(err) };
  }
  redirect(storePath(store, `/admin/policies?saved=${kind}#${kind}`));
}

export async function removePolicyAction(store: string, formData: FormData): Promise<void> {
  const session = await requireOwner(store);
  const kind = String(formData.get("kind") ?? "");
  if (!isStorePolicyKind(kind)) return;
  await deleteStorePolicy(session, kind);
  redirect(storePath(store, `/admin/policies?removed=${kind}#${kind}`));
}

/** The template text for the editor; nothing is saved. */
export async function policyTemplateAction(store: string, kind: StorePolicyKind): Promise<{ body?: string; error?: string }> {
  const session = await requireOwner(store);
  try {
    return { body: (await getStorePolicyTemplate(session, kind)).body };
  } catch (err) {
    return { error: apiErrorMessage(err, "Couldn't load the template. Please try again.") };
  }
}
