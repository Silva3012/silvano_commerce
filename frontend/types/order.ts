import { PaymentCheckout, PaymentStatus } from "@/types/payments";

export interface OrderItem {
    id: string;
    productVariantId: string;
    productId: string;
    productName: string;
    selectedVariation: string;
    quantity: number;
    unitPrice: number;
    subtotal: number;
}

export interface Order {
    id: string;
    customerId: string;
    customerName: string;
    customerEmail: string;
    status: string;
    totalAmount: number;
    createdAt: string;
    items: OrderItem[];
    paymentStatus: PaymentStatus;
    paidAt: string | null;
    /** Only on the response to placing an order that needs paying: where to send the shopper to pay. */
    payment?: PaymentCheckout | null;
    /** How the order reaches the shopper; null only for orders placed before shoppers could choose. */
    fulfilment?: OrderFulfilment | null;
}

export type FulfilmentMethod = "Collection" | "Delivery";

/** A South African delivery address. `line2` (complex or unit) is optional. */
export interface DeliveryAddress {
    line1: string;
    line2: string | null;
    suburb: string;
    city: string;
    province: string;
    postalCode: string;
}

export interface OrderFulfilment {
    method: FulfilmentMethod;
    address: DeliveryAddress | null;
    note: string | null;
}

/** South Africa's nine provinces, as the API accepts them. */
export const PROVINCES = [
    "Eastern Cape", "Free State", "Gauteng", "KwaZulu-Natal", "Limpopo",
    "Mpumalanga", "North West", "Northern Cape", "Western Cape",
] as const;

export interface CreateOrderItemRequest {
    productVariantId: string;
    quantity: number;
}

export interface CreateOrderRequest {
    customerName: string;
    customerEmail: string;
    items: CreateOrderItemRequest[];
    /** The shopper ticked "send me news and offers". Unticked never removes consent given before. */
    marketingConsent?: boolean;
    /** Collect or deliver. The store arranges delivery itself: nothing is added to the total. */
    fulfilment?: { method: FulfilmentMethod; address?: DeliveryAddress | null; note?: string | null };
}
