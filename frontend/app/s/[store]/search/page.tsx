import Link from "next/link";
import { searchProducts } from "@/features/ai-search/api";
import { AiSearchCriteria } from "@/types/ai-search";
import { ProductCard } from "@/features/products/ProductCard";
import { storePath } from "@/lib/store-path";

function describeCriteria(criteria: AiSearchCriteria): string {
  const parts: string[] = [];
  if (criteria.category) parts.push(criteria.category);
  if (criteria.colour) parts.push(criteria.colour);
  if (criteria.texture) parts.push(criteria.texture);
  if (criteria.size) parts.push(`size ${criteria.size}`);
  if (criteria.minLength !== null && criteria.maxLength !== null) {
    parts.push(`${criteria.minLength}"–${criteria.maxLength}"`);
  } else if (criteria.maxLength !== null) {
    parts.push(`up to ${criteria.maxLength}"`);
  } else if (criteria.minLength !== null) {
    parts.push(`from ${criteria.minLength}"`);
  }
  if (criteria.maxPrice !== null) parts.push(`under R${criteria.maxPrice}`);

  return parts.length > 0 ? parts.join(", ") : "anything in the catalogue";
}

export default async function SearchPage({ params, searchParams }: PageProps<"/s/[store]/search">) {
  const { store } = await params;
  const { q } = await searchParams;
  const query = typeof q === "string" ? q : "";

  if (!query.trim()) {
    return (
      <main className="flex-1 max-w-6xl mx-auto px-6 md:px-12 py-10 w-full">
        <h1 className="font-display text-2xl font-medium mb-4">Search</h1>
        <p className="text-ink-muted">
          Describe what you&apos;re looking for from the{" "}
          <Link href={storePath(store, "/")} className="underline">
            homepage
          </Link>
          .
        </p>
      </main>
    );
  }

  let result;
  try {
    result = await searchProducts(store, query);
  } catch (err) {
    const tooMany = err instanceof Error && err.message.startsWith("API error 429");
    return (
      <main className="flex-1 max-w-6xl mx-auto px-6 md:px-12 py-10 w-full">
        <h1 className="font-display text-2xl font-medium mb-4">Search</h1>
        <p className="text-ink-muted">
          {tooMany
            ? "You've searched a lot in a short time. Please wait a minute and try again."
            : "AI search is temporarily unavailable."}
        </p>
        <Link href={storePath(store, "/products")} className="inline-block mt-4 text-sm underline">
          Browse all products instead
        </Link>
      </main>
    );
  }

  return (
    <main className="flex-1 max-w-6xl mx-auto px-6 md:px-12 py-10 w-full">
      <h1 className="font-display text-2xl font-medium mb-2">Search</h1>
      <p className="text-sm text-ink-muted mb-7">
        Searching for: {describeCriteria(result.interpretedCriteria)}
      </p>

      {result.products.length === 0 ? (
        <div>
          <p className="text-ink-muted">No products matched that search.</p>
          <Link href={storePath(store, "/products")} className="inline-block mt-4 text-sm underline">
            Browse all products
          </Link>
        </div>
      ) : (
        <div className="grid gap-7" style={{ gridTemplateColumns: "repeat(auto-fill, minmax(230px, 1fr))" }}>
          {result.products.map((product) => (
            <ProductCard store={store} key={product.id} product={product} />
          ))}
        </div>
      )}
    </main>
  );
}
