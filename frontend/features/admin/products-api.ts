import { apiFetch } from "@/lib/api-client";
import { AdminSession } from "@/types/auth";
import { Product, ProductDetail, ProductVariant } from "@/types/product";

function authHeaders(session: AdminSession) {
  return { Authorization: `Bearer ${session.token}` };
}

export function getAdminProducts(session: AdminSession): Promise<Product[]> {
  return apiFetch<Product[]>(session.store, "/api/products?includeInactive=true", {
    headers: authHeaders(session),
    cache: "no-store",
  });
}

export function getAdminProduct(session: AdminSession, id: string): Promise<ProductDetail> {
  return apiFetch<ProductDetail>(session.store, `/api/products/${id}?includeInactive=true`, {
    headers: authHeaders(session),
    cache: "no-store",
  });
}

export interface ProductInput {
  name: string;
  description?: string;
  categoryId: string;
  basePrice: number;
}

export function createProduct(session: AdminSession, input: ProductInput): Promise<Product> {
  return apiFetch<Product>(session.store, "/api/products", {
    method: "POST",
    headers: authHeaders(session),
    body: JSON.stringify(input),
  });
}

export function updateProduct(session: AdminSession, id: string, input: ProductInput): Promise<Product> {
  return apiFetch<Product>(session.store, `/api/products/${id}`, {
    method: "PUT",
    headers: authHeaders(session),
    body: JSON.stringify(input),
  });
}

export function deactivateProduct(session: AdminSession, id: string): Promise<void> {
  return apiFetch<void>(session.store, `/api/products/${id}`, {
    method: "DELETE",
    headers: authHeaders(session),
  });
}

export function reactivateProduct(session: AdminSession, id: string): Promise<void> {
  return apiFetch<void>(session.store, `/api/products/${id}/reactivate`, {
    method: "POST",
    headers: authHeaders(session),
  });
}

export function uploadProductImage(session: AdminSession, id: string, file: File): Promise<Product> {
  const formData = new FormData();
  formData.set("file", file);
  return apiFetch<Product>(session.store, `/api/products/${id}/image`, {
    method: "POST",
    headers: authHeaders(session),
    body: formData,
  });
}

export function removeProductImage(session: AdminSession, id: string): Promise<void> {
  return apiFetch<void>(session.store, `/api/products/${id}/image`, {
    method: "DELETE",
    headers: authHeaders(session),
  });
}

export interface VariantInput {
  sku: string;
  length?: string;
  colour?: string;
  texture?: string;
  size?: string;
  price: number;
}

export function createVariant(session: AdminSession, productId: string, input: VariantInput): Promise<ProductVariant> {
  return apiFetch<ProductVariant>(session.store, `/api/products/${productId}/variants`, {
    method: "POST",
    headers: authHeaders(session),
    body: JSON.stringify(input),
  });
}

export function updateVariant(
  session: AdminSession,
  productId: string,
  variantId: string,
  input: VariantInput
): Promise<ProductVariant> {
  return apiFetch<ProductVariant>(session.store, `/api/products/${productId}/variants/${variantId}`, {
    method: "PUT",
    headers: authHeaders(session),
    body: JSON.stringify(input),
  });
}

export function deactivateVariant(session: AdminSession, productId: string, variantId: string): Promise<void> {
  return apiFetch<void>(session.store, `/api/products/${productId}/variants/${variantId}`, {
    method: "DELETE",
    headers: authHeaders(session),
  });
}

export function reactivateVariant(session: AdminSession, productId: string, variantId: string): Promise<void> {
  return apiFetch<void>(session.store, `/api/products/${productId}/variants/${variantId}/reactivate`, {
    method: "POST",
    headers: authHeaders(session),
  });
}
