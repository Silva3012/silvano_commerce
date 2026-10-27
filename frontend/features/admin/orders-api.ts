import { apiFetch } from "@/lib/api-client";
import { Order } from "@/types/order";

function authHeaders(token: string) {
  return { Authorization: `Bearer ${token}` };
}

export function getAdminOrders(token: string): Promise<Order[]> {
  return apiFetch<Order[]>("/api/orders", {
    headers: authHeaders(token),
    cache: "no-store",
  });
}

export function getAdminOrder(token: string, id: string): Promise<Order> {
  return apiFetch<Order>(`/api/orders/${id}`, {
    headers: authHeaders(token),
    cache: "no-store",
  });
}

export function updateOrderStatus(token: string, id: string, status: string): Promise<Order> {
  return apiFetch<Order>(`/api/orders/${id}/status`, {
    method: "PUT",
    headers: authHeaders(token),
    body: JSON.stringify({ status }),
  });
}
