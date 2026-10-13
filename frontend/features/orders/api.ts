import { apiFetch } from "@/lib/api-client";
import { CreateOrderRequest, Order } from "@/types/order";

export function createOrder(request: CreateOrderRequest): Promise<Order> {
  return apiFetch<Order>("/api/orders", {
    method: "POST",
    body: JSON.stringify(request),
  });
}
