import { apiFetch } from "@/lib/api-client";
import { CreateOrderRequest, Order, ShopperOrder } from "@/types/order";

export function createOrder(store: string, request: CreateOrderRequest): Promise<Order> {
  return apiFetch<Order>(store, "/api/orders", {
    method: "POST",
    body: JSON.stringify(request),
  });
}

/** The order a status page key names, or null when the key is broken or belongs to another store (the API's 404). */
export async function getOrderStatus(store: string, key: string): Promise<ShopperOrder | null> {
  try {
    return await apiFetch<ShopperOrder>(store, `/api/order-status?key=${encodeURIComponent(key)}`);
  } catch (err) {
    if (err instanceof Error && err.message.startsWith("API error 404")) return null;
    throw err;
  }
}
