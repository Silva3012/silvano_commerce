import { apiFetch } from "@/lib/api-client";
import { AdminSession } from "@/types/auth";
import { Category } from "@/types/category";

function authHeaders(session: AdminSession) {
  return { Authorization: `Bearer ${session.token}` };
}

export function getAdminCategories(session: AdminSession): Promise<Category[]> {
  return apiFetch<Category[]>(session.store, "/api/categories?includeInactive=true", {
    headers: authHeaders(session),
    cache: "no-store",
  });
}

export interface CategoryInput {
  name: string;
  description?: string;
}

export function createCategory(session: AdminSession, input: CategoryInput): Promise<Category> {
  return apiFetch<Category>(session.store, "/api/categories", {
    method: "POST",
    headers: authHeaders(session),
    body: JSON.stringify(input),
  });
}

export function deactivateCategory(session: AdminSession, id: string): Promise<void> {
  return apiFetch<void>(session.store, `/api/categories/${id}`, {
    method: "DELETE",
    headers: authHeaders(session),
  });
}

export function reactivateCategory(session: AdminSession, id: string): Promise<void> {
  return apiFetch<void>(session.store, `/api/categories/${id}/reactivate`, {
    method: "POST",
    headers: authHeaders(session),
  });
}
