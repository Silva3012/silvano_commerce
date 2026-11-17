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
}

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
}
