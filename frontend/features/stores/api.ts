import { Store } from "@/types/store";

const API_BASE_URL = process.env.API_BASE_URL_INTERNAL ?? process.env.NEXT_PUBLIC_API_BASE_URL ?? "http://localhost:5172";

/** Looks a store up by slug; null when it doesn't exist or isn't active yet. */
export async function getStore(slug: string): Promise<Store | null> {
  const response = await fetch(`${API_BASE_URL}/api/stores/${encodeURIComponent(slug)}`, { cache: "no-store" });
  if (response.status === 404) return null;
  if (!response.ok) throw new Error(`API error ${response.status}`);
  return response.json() as Promise<Store>;
}
