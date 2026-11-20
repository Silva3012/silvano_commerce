"use server";

import { redirect } from "next/navigation";
import { apiFetch } from "@/lib/api-client";
import { storePath } from "@/lib/store-path";
import { Category } from "@/types/category";
import { ProductDraft } from "@/types/product-draft";
import { requireAdminToken } from "./require-token";
import { createCategory } from "./categories-api";
import { createProduct, createVariant, uploadProductImage } from "./products-api";

/** What a draft or save attempt came back with: the draft, or a message to show. */
export interface DraftResult {
  draft?: ProductDraft;
  error?: string;
}

function message(err: unknown, fallback: string): string {
  if (!(err instanceof Error)) return fallback;
  if (err.message.startsWith("API error 429")) return "You've drafted a lot this hour. Wait a while, or fill the form in yourself.";
  if (err.message.startsWith("API error 503")) return "The listing assistant is busy or unavailable right now. Fill the form in yourself, or try again shortly.";
  if (err.message.startsWith("API error 400")) return err.message.replace(/^API error \d+: /, "").trim() || fallback;
  return fallback;
}

/** Sends the owner's notes and/or (already resized) photo to the listing assistant. Saves nothing. */
export async function draftProductAction(store: string, formData: FormData): Promise<DraftResult> {
  const session = await requireAdminToken(store);
  const body = new FormData();
  const notes = String(formData.get("notes") ?? "").trim();
  if (notes) body.append("notes", notes);
  const image = formData.get("image");
  if (image instanceof File && image.size > 0) body.append("image", image, image.name);
  try {
    const draft = await apiFetch<ProductDraft>(store, "/api/ai/product-draft", {
      method: "POST",
      headers: { Authorization: `Bearer ${session.token}` },
      body,
    });
    return { draft };
  } catch (err) {
    return { error: message(err, "The draft didn't work. Fill the form in yourself, or try again.") };
  }
}

/** Creates the category the assistant suggested, when the owner asks for it. */
export async function createSuggestedCategoryAction(store: string, name: string): Promise<{ category?: Category; error?: string }> {
  const session = await requireAdminToken(store);
  try {
    return { category: await createCategory(session, { name }) };
  } catch (err) {
    return { error: message(err, "The category couldn't be created.") };
  }
}

export interface SaveVariant {
  sku: string;
  colour: string | null;
  texture: string | null;
  size: string | null;
  length: string | null;
}

/**
 * Saves a product through the usual endpoints: the product, then each variant the owner kept (at the product's price,
 * 0 in stock), then the photo. Goes to the product's page; if a later step failed, the product is already there and
 * the page says what's left to do.
 */
export async function saveNewProductAction(store: string, formData: FormData): Promise<{ error?: string }> {
  const session = await requireAdminToken(store);
  const basePrice = Number(formData.get("basePrice"));
  let product;
  try {
    product = await createProduct(session, {
      name: String(formData.get("name") ?? ""),
      description: String(formData.get("description") ?? "") || undefined,
      categoryId: String(formData.get("categoryId") ?? ""),
      basePrice,
    });
  } catch (err) {
    return { error: message(err, "The product couldn't be saved.") };
  }

  const problems: string[] = [];
  const variants = JSON.parse(String(formData.get("variants") ?? "[]")) as SaveVariant[];
  for (const v of variants) {
    try {
      await createVariant(session, product.id, {
        sku: v.sku,
        colour: v.colour ?? undefined,
        texture: v.texture ?? undefined,
        size: v.size ?? undefined,
        length: v.length ?? undefined,
        price: basePrice,
      });
    } catch (err) {
      problems.push(`variant ${v.sku}: ${message(err, "not saved")}`);
    }
  }
  const image = formData.get("image");
  if (image instanceof File && image.size > 0) {
    try {
      await uploadProductImage(session, product.id, image);
    } catch (err) {
      problems.push(`photo: ${message(err, "not uploaded")}`);
    }
  }

  const query = problems.length ? `?draftIssues=${encodeURIComponent(problems.join("; "))}` : "?created=1";
  redirect(storePath(store, `/admin/products/${product.id}/edit${query}`));
}
