/** A form field the shopper's browser posts to the gateway, in the order the gateway signed it. */
export interface PaymentField {
  name: string;
  value: string;
}

/** Where to send the shopper to pay: a POST of `fields` to `actionUrl` (PayFast's sandbox payment page). */
export interface PaymentCheckout {
  provider: string;
  actionUrl: string;
  fields: PaymentField[];
}

export type PaymentStatus = "NotRequired" | "AwaitingPayment" | "Paid";

export interface OrderPayment {
  orderId: string;
  paymentStatus: PaymentStatus;
  status: string;
}

/** What the store admin sees about its gateway. Secrets never come back from the API. */
export interface PaymentSettings {
  connected: boolean;
  provider: string | null;
  merchantId: string | null;
  hasPassphrase: boolean;
  /** Still connected to PayFast's shared test merchant, which no longer works: the admin page warns. */
  usesTestMerchant: boolean;
  updatedAt: string | null;
}
