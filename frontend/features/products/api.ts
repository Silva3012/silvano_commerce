import { apiFetch } from "@/lib/api-client";
import { Product, ProductDetail } from "@/types/product";

export function getProducts(): Promise<Product[]> {
  return apiFetch<Product[]>("/api/products");
}

export function getProduct(id: string): Promise<ProductDetail> {
  return apiFetch<ProductDetail>(`/api/products/${id}`);
}