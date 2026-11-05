import { apiFetch } from "@/lib/api-client";
import { CreateOrderRequest, Order } from "@/types/order";

export function createOrder(store: string, request: CreateOrderRequest): Promise<Order> {
  return apiFetch<Order>(store, "/api/orders", {
    method: "POST",
    body: JSON.stringify(request),
  });
}
