/** A suggested variant, with a SKU the API made (unique in the store). Price and stock are set when it's saved. */
export interface ProductDraftVariant {
  sku: string;
  colour: string | null;
  texture: string | null;
  size: string | null;
  length: string | null;
}

/**
 * POST /api/ai/product-draft: a draft for the owner to check; nothing is saved. `categoryId` is always one of the
 * store's own (or null), `suggestedCategoryName` a new one they might create, `price` only what their notes said.
 */
export interface ProductDraft {
  name: string;
  description: string;
  categoryId: string | null;
  suggestedCategoryName: string | null;
  price: number | null;
  variants: ProductDraftVariant[];
  /** What the checks changed, in plain words (for example "Price left out: it wasn't in your notes."). */
  warnings: string[];
}
