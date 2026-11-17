import { apiFetch } from "@/lib/api-client";
import { StorePolicy, StorePolicyKind, StorePolicySummary } from "@/types/store-policy";

/** The store's published policies (privacy, returns, terms), in that order. */
export function getStorePolicies(store: string): Promise<StorePolicySummary[]> {
  return apiFetch<StorePolicySummary[]>(store, "/api/store-policies");
}

/** The published policy, or null if the store hasn't published one of that kind. */
export async function getStorePolicy(store: string, kind: StorePolicyKind): Promise<StorePolicy | null> {
  try {
    return await apiFetch<StorePolicy>(store, `/api/store-policies/${kind}`);
  } catch (err) {
    if (err instanceof Error && err.message.startsWith("API error 404")) return null;
    throw err;
  }
}
