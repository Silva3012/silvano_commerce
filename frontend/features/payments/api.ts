import { apiFetch } from "@/lib/api-client";
import { OrderPayment, PaymentCheckout, PaymentMethodOption } from "@/types/payments";

/** The ways shoppers can pay at this store. Empty when it takes test orders without payment. */
export function getPaymentMethods(store: string): Promise<PaymentMethodOption[]> {
  return apiFetch<PaymentMethodOption[]>(store, "/api/payments/methods");
}

export function getOrderPayment(store: string, orderId: string): Promise<OrderPayment> {
  return apiFetch<OrderPayment>(store, `/api/payments/orders/${encodeURIComponent(orderId)}`);
}

/** The shopper cancelled on the gateway: put the order's stock back now rather than when it expires. */
export function releaseUnpaidOrder(store: string, orderId: string): Promise<void> {
  return apiFetch<void>(store, `/api/payments/orders/${encodeURIComponent(orderId)}/release`, { method: "POST" });
}

/**
 * Sends the browser to the gateway's payment page. A redirect checkout (Yoco) is a plain page change. A form checkout
 * (PayFast) expects a POST of the signed fields, so this builds that form and submits it (a link can't carry them).
 */
export function goToPayment(checkout: PaymentCheckout): void {
  if (checkout.method === "redirect") {
    window.location.assign(checkout.actionUrl);
    return;
  }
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
