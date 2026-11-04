import { apiFetch } from "@/lib/api-client";
import { Category } from "@/types/category";

export function getCategories(store: string): Promise<Category[]> {
  return apiFetch<Category[]>(store, "/api/categories");
}
