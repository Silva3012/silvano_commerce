import { apiFetch } from "@/lib/api-client";
import { AdminSession } from "@/types/auth";
import { Order, SalesSummary } from "@/types/order";

function authHeaders(session: AdminSession) {
  return { Authorization: `Bearer ${session.token}` };
}

export function getAdminOrders(session: AdminSession): Promise<Order[]> {
  return apiFetch<Order[]>(session.store, "/api/orders", {
    headers: authHeaders(session),
    cache: "no-store",
  });
}

export function getAdminOrder(session: AdminSession, id: string): Promise<Order> {
  return apiFetch<Order>(session.store, `/api/orders/${id}`, {
    headers: authHeaders(session),
    cache: "no-store",
  });
}

export function updateOrderStatus(session: AdminSession, id: string, status: string): Promise<Order> {
  return apiFetch<Order>(session.store, `/api/orders/${id}/status`, {
    method: "PUT",
    headers: authHeaders(session),
    body: JSON.stringify({ status }),
  });
}

export interface FulfilmentInput {
  status: string;
  trackingNumber: string | null;
  trackingUrl: string | null;
}

export function updateOrderFulfilment(session: AdminSession, id: string, input: FulfilmentInput): Promise<Order> {
  return apiFetch<Order>(session.store, `/api/orders/${id}/fulfilment`, {
    method: "PUT",
    headers: authHeaders(session),
    body: JSON.stringify(input),
  });
}

export function getSalesSummary(session: AdminSession): Promise<SalesSummary> {
  return apiFetch<SalesSummary>(session.store, "/api/orders/sales-summary", { headers: authHeaders(session) });
}
