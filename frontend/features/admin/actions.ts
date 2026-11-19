"use server";

import { redirect } from "next/navigation";
import { storePath } from "@/lib/store-path";
import { requireAdminToken } from "./require-token";
import {
  createProduct as apiCreateProduct,
  updateProduct as apiUpdateProduct,
  deactivateProduct as apiDeactivateProduct,
  reactivateProduct as apiReactivateProduct,
  createVariant as apiCreateVariant,
  updateVariant as apiUpdateVariant,
  deactivateVariant as apiDeactivateVariant,
  reactivateVariant as apiReactivateVariant,
  uploadProductImage as apiUploadProductImage,
  removeProductImage as apiRemoveProductImage,
  ProductInput,
  VariantInput,
} from "./products-api";
import {
  createCategory as apiCreateCategory,
  deactivateCategory as apiDeactivateCategory,
  reactivateCategory as apiReactivateCategory,
  CategoryInput,
} from "./categories-api";
import { updateOrderStatus as apiUpdateOrderStatus } from "./orders-api";
import { updateStock as apiUpdateStock } from "./inventory-api";
import { askAdminAssistant as apiAskAdminAssistant } from "./ai-api";
import { updateStoreSettings as apiUpdateStoreSettings } from "./store-settings-api";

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

export async function createProductAction(store: string, _prev: FormState, formData: FormData): Promise<FormState> {
  const session = await requireAdminToken(store);
  let product;
  try {
    product = await apiCreateProduct(session, readProductInput(formData));
  } catch (err) {
    return { error: errorMessage(err) };
  }
  // Straight to the edit page, not the list - image upload and variants both require a product
  // id to already exist, so this is the first point either becomes possible.
  redirect(storePath(store, `/admin/products/${product.id}/edit`));
}

export async function updateProductAction(store: string, id: string, _prev: FormState, formData: FormData): Promise<FormState> {
  const session = await requireAdminToken(store);
  try {
    await apiUpdateProduct(session, id, readProductInput(formData));
  } catch (err) {
    return { error: errorMessage(err) };
  }
  redirect(storePath(store, "/admin/products"));
}

export async function deactivateProductAction(store: string, formData: FormData): Promise<void> {
  const session = await requireAdminToken(store);
  const id = String(formData.get("id") ?? "");
  await apiDeactivateProduct(session, id);
  redirect(storePath(store, "/admin/products"));
}

export async function reactivateProductAction(store: string, formData: FormData): Promise<void> {
  const session = await requireAdminToken(store);
  const id = String(formData.get("id") ?? "");
  // The backend rejects reactivation while the product's category is inactive - show that
  // message on the list instead of letting the throw become Next's error page.
  let error: string | undefined;
  try {
    await apiReactivateProduct(session, id);
  } catch (err) {
    error = errorMessage(err);
  }
  redirect(storePath(store, error ? `/admin/products?error=${encodeURIComponent(error)}` : "/admin/products"));
}

export async function uploadProductImageAction(
  store: string,
  productId: string,
  _prev: FormState,
  formData: FormData
): Promise<FormState> {
  const session = await requireAdminToken(store);
  const file = formData.get("file");
  if (!(file instanceof File) || file.size === 0) {
    return { error: "Choose an image file first." };
  }
  try {
    await apiUploadProductImage(session, productId, file);
  } catch (err) {
    return { error: errorMessage(err) };
  }
  redirect(storePath(store, `/admin/products/${productId}/edit`));
}

export async function removeProductImageAction(store: string, formData: FormData): Promise<void> {
  const session = await requireAdminToken(store);
  const productId = String(formData.get("productId") ?? "");
  await apiRemoveProductImage(session, productId);
  redirect(storePath(store, `/admin/products/${productId}/edit`));
}

function readCategoryInput(formData: FormData): CategoryInput {
  return {
    name: String(formData.get("name") ?? "").trim(),
    description: String(formData.get("description") ?? "").trim() || undefined,
  };
}

export async function createCategoryAction(store: string, _prev: FormState, formData: FormData): Promise<FormState> {
  const session = await requireAdminToken(store);
  try {
    await apiCreateCategory(session, readCategoryInput(formData));
  } catch (err) {
    return { error: errorMessage(err) };
  }
  redirect(storePath(store, "/admin/categories"));
}

export async function deactivateCategoryAction(store: string, formData: FormData): Promise<void> {
  const session = await requireAdminToken(store);
  const id = String(formData.get("id") ?? "");
  await apiDeactivateCategory(session, id);
  redirect(storePath(store, "/admin/categories"));
}

export async function reactivateCategoryAction(store: string, formData: FormData): Promise<void> {
  const session = await requireAdminToken(store);
  const id = String(formData.get("id") ?? "");
  await apiReactivateCategory(session, id);
  redirect(storePath(store, "/admin/categories"));
}

function readVariantInput(formData: FormData): VariantInput {
  return {
    sku: String(formData.get("sku") ?? "").trim(),
    length: String(formData.get("length") ?? "").trim() || undefined,
    colour: String(formData.get("colour") ?? "").trim() || undefined,
    texture: String(formData.get("texture") ?? "").trim() || undefined,
    size: String(formData.get("size") ?? "").trim() || undefined,
    price: Number(formData.get("price")),
  };
}

export async function createVariantAction(
  store: string,
  productId: string,
  _prev: FormState,
  formData: FormData
): Promise<FormState> {
  const session = await requireAdminToken(store);
  try {
    await apiCreateVariant(session, productId, readVariantInput(formData));
  } catch (err) {
    return { error: errorMessage(err) };
  }
  redirect(storePath(store, `/admin/products/${productId}/edit`));
}

export async function updateVariantAction(
  store: string,
  productId: string,
  variantId: string,
  _prev: FormState,
  formData: FormData
): Promise<FormState> {
  const session = await requireAdminToken(store);
  try {
    await apiUpdateVariant(session, productId, variantId, readVariantInput(formData));
  } catch (err) {
    return { error: errorMessage(err) };
  }
  redirect(storePath(store, `/admin/products/${productId}/edit`));
}

export async function deactivateVariantAction(store: string, formData: FormData): Promise<void> {
  const session = await requireAdminToken(store);
  const productId = String(formData.get("productId") ?? "");
  const variantId = String(formData.get("variantId") ?? "");
  await apiDeactivateVariant(session, productId, variantId);
  redirect(storePath(store, `/admin/products/${productId}/edit`));
}

export async function reactivateVariantAction(store: string, formData: FormData): Promise<void> {
  const session = await requireAdminToken(store);
  const productId = String(formData.get("productId") ?? "");
  const variantId = String(formData.get("variantId") ?? "");
  await apiReactivateVariant(session, productId, variantId);
  redirect(storePath(store, `/admin/products/${productId}/edit`));
}

export async function updateOrderStatusAction(
  store: string,
  orderId: string,
  _prev: FormState,
  formData: FormData
): Promise<FormState> {
  const session = await requireAdminToken(store);
  const status = String(formData.get("status") ?? "");
  try {
    await apiUpdateOrderStatus(session, orderId, status);
  } catch (err) {
    return { error: errorMessage(err) };
  }
  redirect(storePath(store, `/admin/orders/${orderId}`));
}

export async function updateStockAction(store: string, formData: FormData): Promise<void> {
  const session = await requireAdminToken(store);
  const productVariantId = String(formData.get("productVariantId") ?? "");
  const quantity = Number(formData.get("quantity"));
  let error: string | null = null;
  try {
    await apiUpdateStock(session, productVariantId, quantity);
  } catch (err) {
    // e.g. 409: an order took stock between loading and saving. The page shows why and the current numbers.
    error = errorMessage(err);
  }
  redirect(storePath(store, error ? `/admin/inventory?error=${encodeURIComponent(error)}` : "/admin/inventory"));
}

export async function updateStoreSettingsAction(store: string, _prev: FormState, formData: FormData): Promise<FormState> {
  const session = await requireAdminToken(store);
  const field = (name: string) => String(formData.get(name) ?? "").trim();
  try {
    await apiUpdateStoreSettings(session, {
      storeName: field("storeName"),
      heroEyebrow: field("heroEyebrow"),
      heroHeadline: field("heroHeadline"),
      heroSubtext: field("heroSubtext"),
      searchPlaceholder: field("searchPlaceholder"),
      businessDescription: field("businessDescription"),
    });
  } catch (err) {
    return { error: errorMessage(err) };
  }
  redirect(storePath(store, "/admin/settings?saved=1"));
}

export async function askAdminAssistantAction(
  store: string,
  _prev: AdminAssistantFormState,
  formData: FormData
): Promise<AdminAssistantFormState> {
  const session = await requireAdminToken(store);
  const question = String(formData.get("question") ?? "").trim();
  if (!question) {
    return { error: "Enter a question first." };
  }
  try {
    const result = await apiAskAdminAssistant(session, question);
    return { answer: result.answer, toolCalls: result.toolCalls };
  } catch (err) {
    return { error: errorMessage(err) };
  }
}
