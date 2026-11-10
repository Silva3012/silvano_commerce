import { ProductVariant } from "@/types/product";

const LETTER_SIZES = ["XXS", "XS", "S", "M", "L", "XL", "XXL", "XXXL"];

/** Lower ranks first: letter sizes in wearing order, then numeric sizes ascending, then anything else. */
function sizeRank(size: string | null): [number, number, string] {
  const value = (size ?? "").trim().toUpperCase();
  const letter = LETTER_SIZES.indexOf(value);
  if (letter >= 0) return [0, letter, ""];
  const numeric = Number.parseFloat(value);
  if (!Number.isNaN(numeric)) return [1, numeric, ""];
  return [2, 0, value];
}

/**
 * Variants in a stable, shopper-friendly order: grouped by colour (then length/texture), with sizes in
 * natural order (S, M, L - not alphabetical L, M, S). The API returns them in storage order, which shifts.
 */
export function sortVariants(variants: ProductVariant[]): ProductVariant[] {
  const text = (value: string | null) => (value ?? "").toLowerCase();
  return [...variants].sort((a, b) => {
    for (const key of ["colour", "length", "texture"] as const) {
      const byText = text(a[key]).localeCompare(text(b[key]));
      if (byText !== 0) return byText;
    }
    const [groupA, rankA, restA] = sizeRank(a.size);
    const [groupB, rankB, restB] = sizeRank(b.size);
    return groupA - groupB || rankA - rankB || restA.localeCompare(restB) || a.sku.localeCompare(b.sku);
  });
}
