import { apiFetch } from "@/lib/api-client";
import { StoreVideo } from "@/types/video";

/** The store's active videos, in the order the store chose. */
export function getStoreVideos(store: string): Promise<StoreVideo[]> {
  return apiFetch<StoreVideo[]>(store, "/api/store-videos");
}
