import { apiFetch } from "@/lib/api-client";
import { Product } from "@/types/product";

export function getRecommendations(productId: string): Promise<Product[]> {
  return apiFetch<Product[]>("/api/ai/recommendations", {
    method: "POST",
    body: JSON.stringify({ productId }),
  });
}
