"use server";

import { redirect } from "next/navigation";
import { requireOwner } from "@/features/auth/session";
import { apiErrorMessage } from "@/lib/api-error";
import { storePath } from "@/lib/store-path";
import { disconnectPayments, savePayFastSettings, connectPayFastTestMerchant } from "./payments-api";

export interface PayFastFormState {
  error?: string;
}

export async function savePayFastAction(store: string, _prev: PayFastFormState, formData: FormData): Promise<PayFastFormState> {
  const session = await requireOwner(store);
  const field = (name: string) => String(formData.get(name) ?? "").trim();
  try {
    await savePayFastSettings(session, {
      merchantId: field("merchantId"),
      merchantKey: field("merchantKey"),
      passphrase: field("passphrase") || null,
    });
  } catch (err) {
    return { error: apiErrorMessage(err) };
  }
  redirect(storePath(store, "/admin/payments?saved=1"));
}

export async function connectTestMerchantAction(store: string): Promise<void> {
  const session = await requireOwner(store);
  await connectPayFastTestMerchant(session);
  redirect(storePath(store, "/admin/payments?saved=1"));
}

export async function disconnectPaymentsAction(store: string): Promise<void> {
  const session = await requireOwner(store);
  await disconnectPayments(session);
  redirect(storePath(store, "/admin/payments?disconnected=1"));
}
