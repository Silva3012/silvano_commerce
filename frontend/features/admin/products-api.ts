import { apiFetch } from "@/lib/api-client";
import { Product, ProductDetail, ProductVariant } from "@/types/product";

function authHeaders(token: string) {
  return { Authorization: `Bearer ${token}` };
}

export function getAdminProducts(token: string): Promise<Product[]> {
  return apiFetch<Product[]>("/api/products?includeInactive=true", {
    headers: authHeaders(token),
    cache: "no-store",
  });
}

export function getAdminProduct(token: string, id: string): Promise<ProductDetail> {
  return apiFetch<ProductDetail>(`/api/products/${id}?includeInactive=true`, {
    headers: authHeaders(token),
    cache: "no-store",
  });
}

export interface ProductInput {
  name: string;
  description?: string;
  categoryId: string;
  basePrice: number;
}

export function createProduct(token: string, input: ProductInput): Promise<Product> {
  return apiFetch<Product>("/api/products", {
    method: "POST",
    headers: authHeaders(token),
    body: JSON.stringify(input),
  });
}

export function updateProduct(token: string, id: string, input: ProductInput): Promise<Product> {
  return apiFetch<Product>(`/api/products/${id}`, {
    method: "PUT",
    headers: authHeaders(token),
    body: JSON.stringify(input),
  });
}

export function deactivateProduct(token: string, id: string): Promise<void> {
  return apiFetch<void>(`/api/products/${id}`, {
    method: "DELETE",
    headers: authHeaders(token),
  });
}

export function reactivateProduct(token: string, id: string): Promise<void> {
  return apiFetch<void>(`/api/products/${id}/reactivate`, {
    method: "POST",
    headers: authHeaders(token),
  });
}

export function uploadProductImage(token: string, id: string, file: File): Promise<Product> {
  const formData = new FormData();
  formData.set("file", file);
  return apiFetch<Product>(`/api/products/${id}/image`, {
    method: "POST",
    headers: authHeaders(token),
    body: formData,
  });
}

export function removeProductImage(token: string, id: string): Promise<void> {
  return apiFetch<void>(`/api/products/${id}/image`, {
    method: "DELETE",
    headers: authHeaders(token),
  });
}

export interface VariantInput {
  sku: string;
  length?: string;
  colour?: string;
  texture?: string;
  price: number;
}

export function createVariant(token: string, productId: string, input: VariantInput): Promise<ProductVariant> {
  return apiFetch<ProductVariant>(`/api/products/${productId}/variants`, {
    method: "POST",
    headers: authHeaders(token),
    body: JSON.stringify(input),
  });
}

export function updateVariant(
  token: string,
  productId: string,
  variantId: string,
  input: VariantInput
): Promise<ProductVariant> {
  return apiFetch<ProductVariant>(`/api/products/${productId}/variants/${variantId}`, {
    method: "PUT",
    headers: authHeaders(token),
    body: JSON.stringify(input),
  });
}

export function deactivateVariant(token: string, productId: string, variantId: string): Promise<void> {
  return apiFetch<void>(`/api/products/${productId}/variants/${variantId}`, {
    method: "DELETE",
    headers: authHeaders(token),
  });
}

export function reactivateVariant(token: string, productId: string, variantId: string): Promise<void> {
  return apiFetch<void>(`/api/products/${productId}/variants/${variantId}/reactivate`, {
    method: "POST",
    headers: authHeaders(token),
  });
}
