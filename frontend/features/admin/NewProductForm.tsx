"use client";

import { useState, useTransition } from "react";
import { useStore } from "@/lib/use-store";
import { resizeImage } from "@/lib/resize-image";
import { Category } from "@/types/category";
import { ProductDraftVariant } from "@/types/product-draft";
import { createSuggestedCategoryAction, draftProductAction, saveNewProductAction } from "./product-draft-actions";

const input = "border rounded px-3 py-2 text-sm";

interface VariantRow extends ProductDraftVariant {
  keep: boolean;
}

/**
 * New product, with an optional AI draft. The owner gives notes and/or a photo; the draft fills the form below and
 * suggests variants, and nothing is saved until they press Save, which creates the product, the variants they kept
 * (at the product's price, 0 in stock) and uploads the same photo. Without a draft it's the plain form.
 */
export function NewProductForm({ categories: initialCategories }: { categories: Category[] }) {
  const store = useStore();
  const [categories, setCategories] = useState(initialCategories);

  const [notes, setNotes] = useState("");
  const [photo, setPhoto] = useState<File | null>(null);
  const [photoPreview, setPhotoPreview] = useState<string | null>(null);
  const [drafting, startDraft] = useTransition();
  const [draftError, setDraftError] = useState<string | null>(null);
  const [warnings, setWarnings] = useState<string[]>([]);
  const [suggestedCategory, setSuggestedCategory] = useState<string | null>(null);

  const [name, setName] = useState("");
  const [description, setDescription] = useState("");
  const [categoryId, setCategoryId] = useState("");
  const [basePrice, setBasePrice] = useState("");
  const [variants, setVariants] = useState<VariantRow[]>([]);
  const [saving, startSave] = useTransition();
  const [saveError, setSaveError] = useState<string | null>(null);

  async function choosePhoto(file: File | undefined) {
    setDraftError(null);
    if (!file) {
      setPhoto(null);
      setPhotoPreview(null);
      return;
    }
    try {
      const resized = await resizeImage(file);
      setPhoto(resized);
      setPhotoPreview(URL.createObjectURL(resized));
    } catch (err) {
      setDraftError(err instanceof Error ? err.message : "The photo couldn't be prepared. Try another one.");
    }
  }

  function draft() {
    setDraftError(null);
    const form = new FormData();
    form.append("notes", notes);
    if (photo) form.append("image", photo);
    startDraft(async () => {
      const result = await draftProductAction(store, form);
      if (!result.draft) {
        setDraftError(result.error ?? "The draft didn't work.");
        return;
      }
      const d = result.draft;
      setName(d.name);
      setDescription(d.description);
      setCategoryId(d.categoryId ?? "");
      setBasePrice(d.price != null ? String(d.price) : "");
      setVariants(d.variants.map((v) => ({ ...v, keep: true })));
      setWarnings(d.warnings);
      setSuggestedCategory(d.suggestedCategoryName);
    });
  }

  function createSuggested() {
    if (!suggestedCategory) return;
    startDraft(async () => {
      const result = await createSuggestedCategoryAction(store, suggestedCategory);
      if (result.category) {
        setCategories((current) => [...current, result.category!]);
        setCategoryId(result.category.id);
        setSuggestedCategory(null);
      } else {
        setDraftError(result.error ?? "The category couldn't be created.");
      }
    });
  }

  function updateVariant(index: number, change: Partial<VariantRow>) {
    setVariants((current) => current.map((v, i) => (i === index ? { ...v, ...change } : v)));
  }

  function save(event: React.FormEvent) {
    event.preventDefault();
    setSaveError(null);
    const form = new FormData();
    form.append("name", name);
    form.append("description", description);
    form.append("categoryId", categoryId);
    form.append("basePrice", basePrice);
    form.append(
      "variants",
      JSON.stringify(
        variants
          .filter((v) => v.keep && v.sku.trim())
          .map((v) => ({ sku: v.sku.trim(), colour: v.colour, texture: v.texture, size: v.size, length: v.length })),
      ),
    );
    if (photo) form.append("image", photo);
    startSave(async () => {
      const result = await saveNewProductAction(store, form);
      // Success redirects; only a failure comes back.
      if (result?.error) setSaveError(result.error);
    });
  }

  return (
    <div className="flex flex-col gap-8 max-w-2xl">
      <section className="border rounded-lg p-4" data-testid="ai-draft">
        <h2 className="font-medium mb-1">Draft with AI</h2>
        <p className="text-sm text-gray-600 mb-3">
          Describe the product, add a photo, or both. The draft fills the form below for you to check; nothing is saved
          until you press Save. Prices are only used if you write them, and stock is never filled in.
        </p>
        <label className="flex flex-col gap-1 text-sm mb-3">
          Notes
          <textarea
            value={notes}
            onChange={(e) => setNotes(e.target.value)}
            maxLength={2000}
            rows={3}
            placeholder="e.g. Beaded sun dress in sand, sizes S, M and L, R450"
            className={input}
          />
        </label>
        <label className="flex flex-col gap-1 text-sm mb-3">
          Photo <span className="text-xs text-gray-500">(optional; also used as the product photo when you save)</span>
          <input type="file" accept="image/jpeg,image/png,image/webp" onChange={(e) => choosePhoto(e.target.files?.[0])} />
        </label>
        {photoPreview && (
          // eslint-disable-next-line @next/next/no-img-element -- a local preview of the photo just chosen
          <img src={photoPreview} alt="Chosen photo" className="h-32 w-32 object-cover rounded mb-3" />
        )}
        <button
          type="button"
          onClick={draft}
          disabled={drafting || (!notes.trim() && !photo)}
          className="border rounded px-4 py-2 text-sm disabled:opacity-50"
        >
          {drafting ? "Drafting…" : "Draft listing"}
        </button>
        {draftError && (
          <p role="alert" className="text-sm text-red-600 mt-3">
            {draftError}
          </p>
        )}
        {warnings.length > 0 && (
          <ul className="text-sm text-amber-800 bg-amber-50 rounded p-3 mt-3 list-disc pl-6" data-testid="draft-warnings">
            {warnings.map((w) => (
              <li key={w}>{w}</li>
            ))}
          </ul>
        )}
        {suggestedCategory && (
          <p className="text-sm mt-3" data-testid="suggested-category">
            None of your categories fits. Suggested: <strong>{suggestedCategory}</strong>{" "}
            <button type="button" onClick={createSuggested} disabled={drafting} className="underline">
              Create it
            </button>
          </p>
        )}
      </section>

      <form onSubmit={save} className="flex flex-col gap-4 max-w-lg">
        <label className="flex flex-col gap-1 text-sm">
          Name
          <input value={name} onChange={(e) => setName(e.target.value)} required maxLength={200} className={input} />
        </label>
        <label className="flex flex-col gap-1 text-sm">
          Description
          <textarea value={description} onChange={(e) => setDescription(e.target.value)} rows={4} className={input} />
        </label>
        <label className="flex flex-col gap-1 text-sm">
          Category
          <select value={categoryId} onChange={(e) => setCategoryId(e.target.value)} required className={input}>
            <option value="" disabled>
              Select a category
            </option>
            {categories.map((category) => (
              <option key={category.id} value={category.id}>
                {category.name}
              </option>
            ))}
          </select>
        </label>
        <label className="flex flex-col gap-1 text-sm">
          Base price (R)
          <input
            type="number"
            step="0.01"
            min="0"
            required
            value={basePrice}
            onChange={(e) => setBasePrice(e.target.value)}
            className={input}
          />
        </label>

        {variants.length > 0 && (
          <fieldset className="flex flex-col gap-2" data-testid="draft-variants">
            <legend className="text-sm font-medium mb-1">Variants to create (at the base price, 0 in stock)</legend>
            {variants.map((v, i) => (
              <div key={i} className="flex flex-wrap items-center gap-2 text-sm">
                <input
                  type="checkbox"
                  checked={v.keep}
                  onChange={(e) => updateVariant(i, { keep: e.target.checked })}
                  aria-label={`Create variant ${v.sku}`}
                />
                <input
                  value={v.sku}
                  onChange={(e) => updateVariant(i, { sku: e.target.value })}
                  maxLength={50}
                  aria-label="SKU"
                  className={`${input} w-36`}
                />
                {(["colour", "texture", "size", "length"] as const).map((field) => (
                  <input
                    key={field}
                    value={v[field] ?? ""}
                    onChange={(e) => updateVariant(i, { [field]: e.target.value || null })}
                    maxLength={50}
                    placeholder={field}
                    aria-label={field}
                    className={`${input} w-24`}
                  />
                ))}
              </div>
            ))}
          </fieldset>
        )}

        {saveError && (
          <p role="alert" className="text-sm text-red-600">
            {saveError}
          </p>
        )}
        <button type="submit" disabled={saving} className="bg-black text-white rounded px-4 py-2 disabled:opacity-50 w-fit">
          {saving ? "Saving…" : "Save"}
        </button>
      </form>
    </div>
  );
}
