import { apiFetch } from "@/lib/api-client";
import { AiProductSearchResult } from "@/types/ai-search";

export function searchProducts(query: string): Promise<AiProductSearchResult> {
  return apiFetch<AiProductSearchResult>("/api/ai/product-search", {
    method: "POST",
    body: JSON.stringify({ query }),
  });
}
