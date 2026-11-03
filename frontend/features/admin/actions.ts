"use server";

import { redirect } from "next/navigation";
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

export async function createProductAction(_prev: FormState, formData: FormData): Promise<FormState> {
  const token = await requireAdminToken();
  let product;
  try {
    product = await apiCreateProduct(token, readProductInput(formData));
  } catch (err) {
    return { error: errorMessage(err) };
  }
  // Straight to the edit page, not the list - image upload and variants both require a product
  // id to already exist, so this is the first point either becomes possible.
  redirect(`/admin/products/${product.id}/edit`);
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

export async function reactivateProductAction(formData: FormData): Promise<void> {
  const token = await requireAdminToken();
  const id = String(formData.get("id") ?? "");
  // The backend rejects reactivation while the product's category is inactive - show that
  // message on the list instead of letting the throw become Next's error page.
  let error: string | undefined;
  try {
    await apiReactivateProduct(token, id);
  } catch (err) {
    error = errorMessage(err);
  }
  redirect(error ? `/admin/products?error=${encodeURIComponent(error)}` : "/admin/products");
}

export async function uploadProductImageAction(
  productId: string,
  _prev: FormState,
  formData: FormData
): Promise<FormState> {
  const token = await requireAdminToken();
  const file = formData.get("file");
  if (!(file instanceof File) || file.size === 0) {
    return { error: "Choose an image file first." };
  }
  try {
    await apiUploadProductImage(token, productId, file);
  } catch (err) {
    return { error: errorMessage(err) };
  }
  redirect(`/admin/products/${productId}/edit`);
}

export async function removeProductImageAction(formData: FormData): Promise<void> {
  const token = await requireAdminToken();
  const productId = String(formData.get("productId") ?? "");
  await apiRemoveProductImage(token, productId);
  redirect(`/admin/products/${productId}/edit`);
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

export async function reactivateCategoryAction(formData: FormData): Promise<void> {
  const token = await requireAdminToken();
  const id = String(formData.get("id") ?? "");
  await apiReactivateCategory(token, id);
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

export async function reactivateVariantAction(formData: FormData): Promise<void> {
  const token = await requireAdminToken();
  const productId = String(formData.get("productId") ?? "");
  const variantId = String(formData.get("variantId") ?? "");
  await apiReactivateVariant(token, productId, variantId);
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

export async function updateStoreSettingsAction(_prev: FormState, formData: FormData): Promise<FormState> {
  const token = await requireAdminToken();
  const field = (name: string) => String(formData.get(name) ?? "").trim();
  try {
    await apiUpdateStoreSettings(token, {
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
  redirect("/admin/settings?saved=1");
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
