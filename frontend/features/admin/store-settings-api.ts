import { apiFetch } from "@/lib/api-client";
import { AdminSession } from "@/types/auth";
import { StoreSettings } from "@/types/store-settings";

export function updateStoreSettings(session: AdminSession, input: StoreSettings): Promise<StoreSettings> {
  return apiFetch<StoreSettings>(session.store, "/api/store-settings", {
    method: "PUT",
    headers: { Authorization: `Bearer ${session.token}` },
    body: JSON.stringify(input),
  });
}
