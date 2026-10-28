import Link from "next/link";
import { getProducts } from "@/features/products/api";
import { ProductCard } from "@/features/products/ProductCard";

export default async function Home() {
  const products = await getProducts();
  const highlights = products.slice(0, 4);

  return (
    <main className="max-w-5xl mx-auto p-8">
      <section className="py-8">
        <h1 className="text-3xl font-semibold">Silvano Commerce</h1>
        <p className="mt-2 text-gray-600 max-w-xl">
          Quality hair products, sourced and sold with care.
        </p>
        <Link
          href="/products"
          className="inline-block mt-4 border rounded-md px-4 py-2 text-sm hover:border-gray-400"
        >
          Browse all products
        </Link>

        <form action="/search" method="get" className="mt-6 flex gap-2 max-w-xl">
          <input
            type="text"
            name="q"
            placeholder="Describe what you're looking for, e.g. affordable straight black hair around 18 inches"
            className="flex-1 border rounded-md px-3 py-2 text-sm"
          />
          <button type="submit" className="border rounded-md px-4 py-2 text-sm hover:border-gray-400">
            Search
          </button>
        </form>
      </section>

      {highlights.length > 0 && (
        <section className="py-4">
          <h2 className="text-lg font-medium mb-4">Featured products</h2>
          <div className="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-4 gap-6">
            {highlights.map((product) => (
              <ProductCard key={product.id} product={product} />
            ))}
          </div>
        </section>
      )}
    </main>
  );
}
