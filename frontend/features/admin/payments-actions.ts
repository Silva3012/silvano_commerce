"use server";

import { redirect } from "next/navigation";
import { requireOwner } from "@/features/auth/session";
import { apiErrorMessage } from "@/lib/api-error";
import { storePath } from "@/lib/store-path";
import { connectGateway, disconnectGateway } from "./payments-api";

export interface GatewayFormState {
  error?: string;
  /** Bumped on every refused save, so the form remounts with the values the owner typed (React resets it otherwise). */
  attempt?: number;
  values?: Record<string, string>;
}

/** Sends every submitted field except the provider itself; blank values go as null (optional fields left empty). */
export async function connectGatewayAction(
  store: string,
  provider: string,
  prev: GatewayFormState,
  formData: FormData
): Promise<GatewayFormState> {
  const session = await requireOwner(store);
  // The form names its secret fields in "$secret" inputs: those are never echoed back to the browser on an error.
  const secret = new Set(formData.getAll("$secret").map(String));
  const values: Record<string, string | null> = {};
  const typed: Record<string, string> = {};
  for (const [name, value] of formData.entries()) {
    if (name.startsWith("$") || typeof value !== "string") continue;
    const trimmed = value.trim();
    values[name] = trimmed === "" ? null : trimmed;
    if (!secret.has(name)) typed[name] = value;
  }
  try {
    await connectGateway(session, provider, values);
  } catch (err) {
    return { error: apiErrorMessage(err), attempt: (prev.attempt ?? 0) + 1, values: typed };
  }
  redirect(storePath(store, `/admin/payments?connected=${encodeURIComponent(provider)}`));
}

export async function disconnectGatewayAction(store: string, provider: string): Promise<void> {
  const session = await requireOwner(store);
  await disconnectGateway(session, provider);
  redirect(storePath(store, `/admin/payments?disconnected=${encodeURIComponent(provider)}`));
}
