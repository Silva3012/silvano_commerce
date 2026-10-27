import { apiFetch } from "@/lib/api-client";
import { InventoryRow } from "@/types/inventory";

function authHeaders(token: string) {
  return { Authorization: `Bearer ${token}` };
}

export function getAdminInventory(token: string): Promise<InventoryRow[]> {
  return apiFetch<InventoryRow[]>("/api/inventory", {
    headers: authHeaders(token),
    cache: "no-store",
  });
}

export function updateStock(token: string, productVariantId: string, quantity: number): Promise<InventoryRow> {
  return apiFetch<InventoryRow>(`/api/inventory/${productVariantId}`, {
    method: "PUT",
    headers: authHeaders(token),
    body: JSON.stringify({ quantity }),
  });
}
