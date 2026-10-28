import Link from "next/link";
import { searchProducts } from "@/features/ai-search/api";
import { AiSearchCriteria } from "@/types/ai-search";
import { ProductCard } from "@/features/products/ProductCard";

function describeCriteria(criteria: AiSearchCriteria): string {
  const parts: string[] = [];
  if (criteria.category) parts.push(criteria.category);
  if (criteria.colour) parts.push(criteria.colour);
  if (criteria.texture) parts.push(criteria.texture);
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

export default async function SearchPage({ searchParams }: PageProps<"/search">) {
  const { q } = await searchParams;
  const query = typeof q === "string" ? q : "";

  if (!query.trim()) {
    return (
      <main className="max-w-5xl mx-auto p-8">
        <h1 className="text-2xl font-semibold mb-4">Search</h1>
        <p className="text-gray-500">
          Describe what you&apos;re looking for from the{" "}
          <Link href="/" className="underline">
            homepage
          </Link>
          .
        </p>
      </main>
    );
  }

  let result;
  try {
    result = await searchProducts(query);
  } catch {
    return (
      <main className="max-w-5xl mx-auto p-8">
        <h1 className="text-2xl font-semibold mb-4">Search</h1>
        <p className="text-gray-700">AI search is temporarily unavailable.</p>
        <Link href="/products" className="inline-block mt-4 text-sm underline">
          Browse all products instead
        </Link>
      </main>
    );
  }

  return (
    <main className="max-w-5xl mx-auto p-8">
      <h1 className="text-2xl font-semibold mb-2">Search</h1>
      <p className="text-sm text-gray-500 mb-6">
        Searching for: {describeCriteria(result.interpretedCriteria)}
      </p>

      {result.products.length === 0 ? (
        <div>
          <p className="text-gray-500">No products matched that search.</p>
          <Link href="/products" className="inline-block mt-4 text-sm underline">
            Browse all products
          </Link>
        </div>
      ) : (
        <div className="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-3 gap-6">
          {result.products.map((product) => (
            <ProductCard key={product.id} product={product} />
          ))}
        </div>
      )}
    </main>
  );
}
