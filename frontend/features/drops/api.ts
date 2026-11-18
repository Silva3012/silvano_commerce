import { apiFetch } from "@/lib/api-client";
import { DropDetail } from "@/types/drop";

/** The drop and its products shown on the storefront, or null if the store has no such drop. */
export async function getDrop(store: string, id: string): Promise<DropDetail | null> {
  try {
    return await apiFetch<DropDetail>(store, `/api/drops/${encodeURIComponent(id)}`);
  } catch (err) {
    if (err instanceof Error && err.message.startsWith("API error 404")) return null;
    throw err;
  }
}
