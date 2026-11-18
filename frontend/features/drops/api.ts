import { apiFetch } from "@/lib/api-client";
import { Drop, DropDetail } from "@/types/drop";

/**
 * The drops shoppers can see: only those with something on sale, upcoming ones first. Empty on any error, so the
 * header, footer and homepage just leave drops out rather than failing.
 */
export async function getDrops(store: string): Promise<Drop[]> {
  return apiFetch<Drop[]>(store, "/api/drops").catch(() => []);
}

/** The drop and its products shown on the storefront, or null if the store has no such drop. */
export async function getDrop(store: string, id: string): Promise<DropDetail | null> {
  try {
    return await apiFetch<DropDetail>(store, `/api/drops/${encodeURIComponent(id)}`);
  } catch (err) {
    if (err instanceof Error && err.message.startsWith("API error 404")) return null;
    throw err;
  }
}
