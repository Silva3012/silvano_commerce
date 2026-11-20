"use server";

import { redirect } from "next/navigation";
import { apiErrorMessage } from "@/lib/api-error";
import { storePath } from "@/lib/store-path";
import { requireAdminToken } from "./require-token";
import { FulfilmentInput, updateOrderFulfilment } from "./orders-api";

export interface FulfilmentStatusFormState {
  error?: string;
  /** What was submitted, so a refused save keeps it (see FulfilmentStatusForm). */
  values?: FulfilmentInput;
  attempt?: number;
}

export async function updateFulfilmentStatusAction(
  store: string,
  orderId: string,
  prev: FulfilmentStatusFormState,
  formData: FormData,
): Promise<FulfilmentStatusFormState> {
  const session = await requireAdminToken(store);
  const status = String(formData.get("status") ?? "");
  const text = (name: string) => String(formData.get(name) ?? "").trim() || null;
  // Tracking only travels with "Shipped"; the fields stay in the form but aren't sent for other steps.
  const values: FulfilmentInput = {
    status,
    trackingNumber: status === "Shipped" ? text("trackingNumber") : null,
    trackingUrl: status === "Shipped" ? text("trackingUrl") : null,
  };

  try {
    await updateOrderFulfilment(session, orderId, values);
  } catch (err) {
    return { error: apiErrorMessage(err), values, attempt: (prev.attempt ?? 0) + 1 };
  }
  redirect(storePath(store, `/admin/orders/${orderId}?fulfilmentSaved=1`));
}
