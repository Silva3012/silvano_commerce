import { apiFetch } from "@/lib/api-client";
import { StoreSettings } from "@/types/store-settings";

export function getStoreSettings(store: string): Promise<StoreSettings> {
  return apiFetch<StoreSettings>(store, "/api/store-settings");
}
