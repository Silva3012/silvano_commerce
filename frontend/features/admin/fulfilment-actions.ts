"use server";

import { redirect } from "next/navigation";
import { requireOwner } from "@/features/auth/session";
import { apiErrorMessage } from "@/lib/api-error";
import { storePath } from "@/lib/store-path";
import { StoreFulfilment } from "@/types/store-settings";
import { updateStoreFulfilment } from "./store-settings-api";

export interface FulfilmentFormState {
  error?: string;
  /** What was submitted, so a refused save keeps the owner's entries (see StoreFulfilmentForm). */
  values?: StoreFulfilment;
  attempt?: number;
}

export async function updateStoreFulfilmentAction(
  store: string,
  _prev: FulfilmentFormState,
  formData: FormData,
): Promise<FulfilmentFormState> {
  const session = await requireOwner(store);
  const text = (name: string) => String(formData.get(name) ?? "").trim() || null;
  const values: StoreFulfilment = {
    offersCollection: formData.get("offersCollection") === "on",
    offersDelivery: formData.get("offersDelivery") === "on",
    collectionDetails: text("collectionDetails"),
    deliveryDetails: text("deliveryDetails"),
  };

  try {
    await updateStoreFulfilment(session, values);
  } catch (err) {
    return { error: apiErrorMessage(err), values, attempt: (_prev.attempt ?? 0) + 1 };
  }
  redirect(storePath(store, "/admin/settings?fulfilmentSaved=1#fulfilment"));
}
