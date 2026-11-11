import { apiFetch } from "@/lib/api-client";
import { AdminSession } from "@/types/auth";
import { PaymentSettings } from "@/types/payments";

function authHeaders(session: AdminSession) {
  return { Authorization: `Bearer ${session.token}` };
}

export function getPaymentSettings(session: AdminSession): Promise<PaymentSettings> {
  return apiFetch<PaymentSettings>(session.store, "/api/store-payments", { headers: authHeaders(session) });
}

export function savePayFastSettings(
  session: AdminSession,
  input: { merchantId: string; merchantKey: string; passphrase: string | null }
): Promise<PaymentSettings> {
  return apiFetch<PaymentSettings>(session.store, "/api/store-payments/payfast", {
    method: "PUT",
    headers: authHeaders(session),
    body: JSON.stringify(input),
  });
}

export function connectPayFastTestMerchant(session: AdminSession): Promise<PaymentSettings> {
  return apiFetch<PaymentSettings>(session.store, "/api/store-payments/payfast/test-merchant", {
    method: "POST",
    headers: authHeaders(session),
  });
}

export function disconnectPayments(session: AdminSession): Promise<void> {
  return apiFetch<void>(session.store, "/api/store-payments", { method: "DELETE", headers: authHeaders(session) });
}
