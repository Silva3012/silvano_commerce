"use server";

import { redirect } from "next/navigation";
import { requireAdminToken } from "./require-token";
import {
  createProduct as apiCreateProduct,
  updateProduct as apiUpdateProduct,
  deactivateProduct as apiDeactivateProduct,
  createVariant as apiCreateVariant,
  updateVariant as apiUpdateVariant,
  deactivateVariant as apiDeactivateVariant,
  ProductInput,
  VariantInput,
} from "./products-api";
import {
  createCategory as apiCreateCategory,
  deactivateCategory as apiDeactivateCategory,
  CategoryInput,
} from "./categories-api";
import { updateOrderStatus as apiUpdateOrderStatus } from "./orders-api";
import { updateStock as apiUpdateStock } from "./inventory-api";
import { askAdminAssistant as apiAskAdminAssistant } from "./ai-api";

export interface FormState {
  error?: string;
}

export interface AdminAssistantFormState {
  answer?: string;
  toolCalls?: string[];
  error?: string;
}

function errorMessage(err: unknown): string {
  if (err instanceof Error) {
    return err.message.replace(/^API error \d+: /, "");
  }
  return "Something went wrong.";
}

function readProductInput(formData: FormData): ProductInput {
  return {
    name: String(formData.get("name") ?? "").trim(),
    description: String(formData.get("description") ?? "").trim() || undefined,
    categoryId: String(formData.get("categoryId") ?? ""),
    basePrice: Number(formData.get("basePrice")),
  };
}

export async function createProductAction(_prev: FormState, formData: FormData): Promise<FormState> {
  const token = await requireAdminToken();
  try {
    await apiCreateProduct(token, readProductInput(formData));
  } catch (err) {
    return { error: errorMessage(err) };
  }
  redirect("/admin/products");
}

export async function updateProductAction(id: string, _prev: FormState, formData: FormData): Promise<FormState> {
  const token = await requireAdminToken();
  try {
    await apiUpdateProduct(token, id, readProductInput(formData));
  } catch (err) {
    return { error: errorMessage(err) };
  }
  redirect("/admin/products");
}

export async function deactivateProductAction(formData: FormData): Promise<void> {
  const token = await requireAdminToken();
  const id = String(formData.get("id") ?? "");
  await apiDeactivateProduct(token, id);
  redirect("/admin/products");
}

function readCategoryInput(formData: FormData): CategoryInput {
  return {
    name: String(formData.get("name") ?? "").trim(),
    description: String(formData.get("description") ?? "").trim() || undefined,
  };
}

export async function createCategoryAction(_prev: FormState, formData: FormData): Promise<FormState> {
  const token = await requireAdminToken();
  try {
    await apiCreateCategory(token, readCategoryInput(formData));
  } catch (err) {
    return { error: errorMessage(err) };
  }
  redirect("/admin/categories");
}

export async function deactivateCategoryAction(formData: FormData): Promise<void> {
  const token = await requireAdminToken();
  const id = String(formData.get("id") ?? "");
  await apiDeactivateCategory(token, id);
  redirect("/admin/categories");
}

function readVariantInput(formData: FormData): VariantInput {
  return {
    sku: String(formData.get("sku") ?? "").trim(),
    length: String(formData.get("length") ?? "").trim() || undefined,
    colour: String(formData.get("colour") ?? "").trim() || undefined,
    texture: String(formData.get("texture") ?? "").trim() || undefined,
    price: Number(formData.get("price")),
  };
}

export async function createVariantAction(
  productId: string,
  _prev: FormState,
  formData: FormData
): Promise<FormState> {
  const token = await requireAdminToken();
  try {
    await apiCreateVariant(token, productId, readVariantInput(formData));
  } catch (err) {
    return { error: errorMessage(err) };
  }
  redirect(`/admin/products/${productId}/edit`);
}

export async function updateVariantAction(
  productId: string,
  variantId: string,
  _prev: FormState,
  formData: FormData
): Promise<FormState> {
  const token = await requireAdminToken();
  try {
    await apiUpdateVariant(token, productId, variantId, readVariantInput(formData));
  } catch (err) {
    return { error: errorMessage(err) };
  }
  redirect(`/admin/products/${productId}/edit`);
}

export async function deactivateVariantAction(formData: FormData): Promise<void> {
  const token = await requireAdminToken();
  const productId = String(formData.get("productId") ?? "");
  const variantId = String(formData.get("variantId") ?? "");
  await apiDeactivateVariant(token, productId, variantId);
  redirect(`/admin/products/${productId}/edit`);
}

export async function updateOrderStatusAction(
  orderId: string,
  _prev: FormState,
  formData: FormData
): Promise<FormState> {
  const token = await requireAdminToken();
  const status = String(formData.get("status") ?? "");
  try {
    await apiUpdateOrderStatus(token, orderId, status);
  } catch (err) {
    return { error: errorMessage(err) };
  }
  redirect(`/admin/orders/${orderId}`);
}

export async function updateStockAction(formData: FormData): Promise<void> {
  const token = await requireAdminToken();
  const productVariantId = String(formData.get("productVariantId") ?? "");
  const quantity = Number(formData.get("quantity"));
  await apiUpdateStock(token, productVariantId, quantity);
  redirect("/admin/inventory");
}

export async function askAdminAssistantAction(
  _prev: AdminAssistantFormState,
  formData: FormData
): Promise<AdminAssistantFormState> {
  const token = await requireAdminToken();
  const question = String(formData.get("question") ?? "").trim();
  if (!question) {
    return { error: "Enter a question first." };
  }
  try {
    const result = await apiAskAdminAssistant(token, question);
    return { answer: result.answer, toolCalls: result.toolCalls };
  } catch (err) {
    return { error: errorMessage(err) };
  }
}
