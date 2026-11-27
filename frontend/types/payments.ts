/** A form field the shopper's browser posts to the gateway, in the order the gateway signed it. */
export interface PaymentField {
  name: string;
  value: string;
}

/**
 * Where to send the shopper to pay. `method` "post": submit `fields` to `actionUrl` as a form (PayFast).
 * "redirect": go to `actionUrl` (Yoco, whose checkout the API already created).
 */
export interface PaymentCheckout {
  provider: string;
  actionUrl: string;
  fields: PaymentField[];
  method: "post" | "redirect";
}

export type PaymentStatus = "NotRequired" | "AwaitingPayment" | "Paid";

export interface OrderPayment {
  orderId: string;
  paymentStatus: PaymentStatus;
  status: string;
}

/** A way shoppers can pay at this store's checkout. */
export interface PaymentMethodOption {
  provider: string;
  displayName: string;
}

/** One value an owner enters to connect a gateway. Secret values are never shown again once saved. */
export interface CredentialField {
  name: string;
  label: string;
  secret: boolean;
  required: boolean;
  help: string | null;
}

/** A connected gateway. Only non-secret settings come back; for secrets, only which ones are set. */
export interface PaymentConnection {
  provider: string;
  displayName: string;
  settings: Record<string, string>;
  secretsSet: string[];
  /** Still connected to PayFast's shared test merchant, which no longer works: the admin page warns. */
  usesTestMerchant: boolean;
  updatedAt: string;
}

export interface AvailableGateway {
  provider: string;
  displayName: string;
  fields: CredentialField[];
}

/** What the store owner sees on the payments page. */
export interface PaymentSettings {
  connected: boolean;
  connections: PaymentConnection[];
  gateways: AvailableGateway[];
}
