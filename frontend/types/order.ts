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
    /** How far the store has got: Unfulfilled, ReadyForCollection, Shipped or Delivered. */
    fulfilmentStatus: FulfilmentStatus;
    trackingNumber: string | null;
    trackingUrl: string | null;
    fulfilmentUpdatedAt: string | null;
    /** Only on the shopper's own orders: the key for the order's status page. */
    statusKey?: string | null;
    /** The phone given with this order, in international form (+27821234567). */
    customerPhone: string | null;
    /** Where the shopper came from: Web (no tag), WhatsApp, Instagram, TikTok or Other. */
    channel: SalesChannel;
    /** The gateway the order is (to be) paid through, e.g. "PayFast" or "Yoco"; null for test orders. */
    paymentProvider?: string | null;
}

export type SalesChannel = "Web" | "WhatsApp" | "Instagram" | "TikTok" | "Other";

/** GET /api/orders/sales-summary. Revenue and per-channel counts leave out cancelled and unpaid orders. */
export interface SalesSummary {
    totalOrders: number;
    totalRevenue: number;
    ordersByStatus: Record<string, number>;
    ordersByChannel: Record<SalesChannel, number>;
    revenueByChannel: Record<SalesChannel, number>;
}

export type FulfilmentStatus = "Unfulfilled" | "ReadyForCollection" | "Shipped" | "Delivered";

/** What the shopper's order status page shows (GET /api/order-status?key=): no email, no street line. */
export interface ShopperOrder {
    id: string;
    customerFirstName: string;
    createdAt: string;
    status: string;
    paymentStatus: string;
    fulfilmentMethod: FulfilmentMethod | null;
    fulfilmentStatus: FulfilmentStatus;
    /** "Being prepared", "Ready for collection", "On its way", "Collected" or "Delivered". */
    fulfilmentLabel: string;
    fulfilmentUpdatedAt: string | null;
    trackingNumber: string | null;
    trackingUrl: string | null;
    deliveryArea: string | null;
    note: string | null;
    totalAmount: number;
    items: OrderItem[];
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
    /** Required. Any common way of writing it; the API stores +27…. */
    phone: string;
    /** The ?ch= tag from the link the shopper followed; none means Web. */
    channel?: string | null;
    /** The shopper ticked "send me news and offers". Unticked never removes consent given before. */
    marketingConsent?: boolean;
    /** Collect or deliver. The store arranges delivery itself: nothing is added to the total. */
    fulfilment?: { method: FulfilmentMethod; address?: DeliveryAddress | null; note?: string | null };
    /** The gateway the shopper chose (a provider from the store's payment methods). Left out: the store's first. */
    paymentProvider?: string | null;
}
