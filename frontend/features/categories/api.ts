import { apiFetch } from "@/lib/api-client";
import { Category } from "@/types/category";

export function getCategories(): Promise<Category[]> {
  return apiFetch<Category[]>("/api/categories");
}
