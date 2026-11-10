import { apiFetch } from "@/lib/api-client";
import { Product, ProductDetail, ProductFilters } from "@/types/product";

export function getProducts(store: string, filters?: ProductFilters): Promise<Product[]> {
  const params = new URLSearchParams();

  if (filters?.category) params.set("category", filters.category);
  if (filters?.colour) params.set("colour", filters.colour);
  if (filters?.texture) params.set("texture", filters.texture);
  if (filters?.size) params.set("size", filters.size);
  if (filters?.minLength !== undefined) params.set("minLength", String(filters.minLength));
  if (filters?.maxLength !== undefined) params.set("maxLength", String(filters.maxLength));

  const query = params.toString();
  return apiFetch<Product[]>(store, `/api/products${query ? `?${query}` : ""}`);
}

export function getProduct(store: string, id: string): Promise<ProductDetail> {
  return apiFetch<ProductDetail>(store, `/api/products/${id}`);
}