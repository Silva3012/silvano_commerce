import { apiFetch } from "@/lib/api-client";
import { Category } from "@/types/category";

function authHeaders(token: string) {
  return { Authorization: `Bearer ${token}` };
}

export function getAdminCategories(token: string): Promise<Category[]> {
  return apiFetch<Category[]>("/api/categories?includeInactive=true", {
    headers: authHeaders(token),
    cache: "no-store",
  });
}

export interface CategoryInput {
  name: string;
  description?: string;
}

export function createCategory(token: string, input: CategoryInput): Promise<Category> {
  return apiFetch<Category>("/api/categories", {
    method: "POST",
    headers: authHeaders(token),
    body: JSON.stringify(input),
  });
}

export function deactivateCategory(token: string, id: string): Promise<void> {
  return apiFetch<void>(`/api/categories/${id}`, {
    method: "DELETE",
    headers: authHeaders(token),
  });
}

export function reactivateCategory(token: string, id: string): Promise<void> {
  return apiFetch<void>(`/api/categories/${id}/reactivate`, {
    method: "POST",
    headers: authHeaders(token),
  });
}
