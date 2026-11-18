import { apiFetch } from "@/lib/api-client";
import { UnsubscribeInfo } from "@/types/marketing";

/** Whose emails a link unsubscribes from, or null when the link isn't valid for this store. */
export async function getUnsubscribeInfo(store: string, token: string): Promise<UnsubscribeInfo | null> {
  try {
    return await apiFetch<UnsubscribeInfo>(store, `/api/unsubscribe?token=${encodeURIComponent(token)}`);
  } catch (err) {
    if (err instanceof Error && err.message.startsWith("API error 404")) return null;
    throw err;
  }
}
