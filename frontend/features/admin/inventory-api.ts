import { apiFetch } from "@/lib/api-client";
import { AdminSession } from "@/types/auth";
import { InventoryRow } from "@/types/inventory";

function authHeaders(session: AdminSession) {
  return { Authorization: `Bearer ${session.token}` };
}

export function getAdminInventory(session: AdminSession): Promise<InventoryRow[]> {
  return apiFetch<InventoryRow[]>(session.store, "/api/inventory", {
    headers: authHeaders(session),
    cache: "no-store",
  });
}

export function updateStock(session: AdminSession, productVariantId: string, quantity: number): Promise<InventoryRow> {
  return apiFetch<InventoryRow>(session.store, `/api/inventory/${productVariantId}`, {
    method: "PUT",
    headers: authHeaders(session),
    body: JSON.stringify({ quantity }),
  });
}
