import { apiFetch } from "@/lib/api-client";
import { StoreSettings } from "@/types/store-settings";

export function getStoreSettings(): Promise<StoreSettings> {
  return apiFetch<StoreSettings>("/api/store-settings");
}
