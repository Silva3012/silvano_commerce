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
}

export interface CreateOrderItemRequest {
    productVariantId: string;
    quantity: number;
}

export interface CreateOrderRequest {
    customerName: string;
    customerEmail: string;
    items: CreateOrderItemRequest[];
}
