import { apiFetch } from "@/lib/api-client";
import { AiProductSearchResult } from "@/types/ai-search";

export function searchProducts(store: string, query: string): Promise<AiProductSearchResult> {
  return apiFetch<AiProductSearchResult>(store, "/api/ai/product-search", {
    method: "POST",
    body: JSON.stringify({ query }),
  });
}
