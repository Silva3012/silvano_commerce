import { apiFetch } from "@/lib/api-client";
import { StoreSettings } from "@/types/store-settings";

export function updateStoreSettings(token: string, input: StoreSettings): Promise<StoreSettings> {
  return apiFetch<StoreSettings>("/api/store-settings", {
    method: "PUT",
    headers: { Authorization: `Bearer ${token}` },
    body: JSON.stringify(input),
  });
}
