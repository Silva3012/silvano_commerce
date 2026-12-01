import { apiFetch } from "@/lib/api-client";
import { AdminSession } from "@/types/auth";
import { PaymentSettings } from "@/types/payments";

function authHeaders(session: AdminSession) {
  return { Authorization: `Bearer ${session.token}` };
}

export function getPaymentSettings(session: AdminSession): Promise<PaymentSettings> {
  return apiFetch<PaymentSettings>(session.store, "/api/store-payments", { headers: authHeaders(session) });
}

/** Connects (or reconnects) one gateway with the owner's values for its fields, e.g. `{ secretKey }` for Yoco. */
export function connectGateway(
  session: AdminSession,
  provider: string,
  values: Record<string, string | null>
): Promise<PaymentSettings> {
  return apiFetch<PaymentSettings>(session.store, `/api/store-payments/${encodeURIComponent(provider.toLowerCase())}`, {
    method: "PUT",
    headers: authHeaders(session),
    body: JSON.stringify(values),
  });
}

export function disconnectGateway(session: AdminSession, provider: string): Promise<void> {
  return apiFetch<void>(session.store, `/api/store-payments/${encodeURIComponent(provider.toLowerCase())}`, {
    method: "DELETE",
    headers: authHeaders(session),
  });
}
