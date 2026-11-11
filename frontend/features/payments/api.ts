import { apiFetch } from "@/lib/api-client";
import { OrderPayment, PaymentCheckout } from "@/types/payments";

/** The gateway the store takes payment through, or null when it takes test orders without payment. */
export async function getPaymentProvider(store: string): Promise<string | null> {
  const { provider } = await apiFetch<{ provider: string | null }>(store, "/api/payments/method");
  return provider;
}

export function getOrderPayment(store: string, orderId: string): Promise<OrderPayment> {
  return apiFetch<OrderPayment>(store, `/api/payments/orders/${encodeURIComponent(orderId)}`);
}

/** The shopper cancelled on the gateway: put the order's stock back now rather than when it expires. */
export function releaseUnpaidOrder(store: string, orderId: string): Promise<void> {
  return apiFetch<void>(store, `/api/payments/orders/${encodeURIComponent(orderId)}/release`, { method: "POST" });
}

/**
 * Sends the browser to the gateway's payment page. The gateway expects a form POST of the signed fields, so this
 * builds that form and submits it (a plain link can't carry them).
 */
export function goToPayment(checkout: PaymentCheckout): void {
  const form = document.createElement("form");
  form.method = "POST";
  form.action = checkout.actionUrl;
  for (const field of checkout.fields) {
    const input = document.createElement("input");
    input.type = "hidden";
    input.name = field.name;
    input.value = field.value;
    form.appendChild(input);
  }
  document.body.appendChild(form);
  form.submit();
}
