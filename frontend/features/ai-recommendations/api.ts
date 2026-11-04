import { apiFetch } from "@/lib/api-client";
import { Product } from "@/types/product";

export function getRecommendations(store: string, productId: string): Promise<Product[]> {
  return apiFetch<Product[]>(store, "/api/ai/recommendations", {
    method: "POST",
    body: JSON.stringify({ productId }),
  });
}
