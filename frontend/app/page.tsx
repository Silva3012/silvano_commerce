import Link from "next/link";
import { getProducts } from "@/features/products/api";
import { getCategories } from "@/features/categories/api";
import { ProductCard } from "@/features/products/ProductCard";

export default async function Home() {
  const [products, categories] = await Promise.all([
    getProducts(),
    getCategories().catch(() => []),
  ]);
  const highlights = products.slice(0, 4);

  return (
    <main className="flex-1">
      <div className="max-w-6xl mx-auto px-6 md:px-12">
        <section className="flex flex-wrap items-center gap-14 py-16 md:py-24">
          <div className="flex-1 min-w-[280px] basis-[440px] flex flex-col gap-6">
            <span className="text-[13px] font-semibold tracking-[0.14em] uppercase text-accent">
              New season arrivals
            </span>
            <h1 className="font-display text-4xl md:text-5xl font-medium leading-tight">
              Hair that
              <br />
              holds its shape.
            </h1>
            <p className="text-ink-muted text-[17px] leading-relaxed max-w-md">
              Quality hair products, sourced and sold with care.
            </p>
            <form action="/search" method="get" className="flex gap-2 max-w-md mt-2">
              <input
                type="text"
                name="q"
                placeholder="Describe what you're looking for, e.g. straight black hair around 18 inches"
                className="flex-1 border border-border rounded-lg px-3.5 py-2.5 text-sm bg-surface"
              />
              <button
                type="submit"
                className="border border-border rounded-lg px-4 py-2.5 text-sm font-semibold bg-surface"
              >
                Search
              </button>
            </form>
            <Link
              href="/products"
              className="inline-flex items-center gap-2 mt-1 px-6 py-3 rounded-lg bg-ink text-white text-[15px] font-semibold w-fit"
            >
              Browse all products
            </Link>
          </div>

          <div className="flex-1 min-w-[280px] basis-[440px]">
            <div className="w-full aspect-[4/5] rounded-2xl bg-stone border border-border flex flex-col items-center justify-center gap-3 text-stone-foreground">
              <svg width="56" height="56" viewBox="0 0 24 24" fill="none" aria-hidden="true">
                <rect x="3" y="4" width="18" height="16" rx="2" stroke="currentColor" strokeWidth="1.3" />
                <circle cx="8.5" cy="9.5" r="1.6" stroke="currentColor" strokeWidth="1.3" />
                <path d="M4 16l5-5 3 3 4-4 4 4" stroke="currentColor" strokeWidth="1.3" strokeLinejoin="round" strokeLinecap="round" />
              </svg>
              <span className="text-[11px] font-semibold tracking-wider uppercase">
                Hero image placeholder
              </span>
            </div>
          </div>
        </section>

        {categories.length > 0 && (
          <section className="pb-16 md:pb-20">
            <h2 className="font-display text-2xl font-medium mb-7">Shop by category</h2>
            <div className="grid gap-6" style={{ gridTemplateColumns: "repeat(auto-fit, minmax(200px, 1fr))" }}>
              {categories.map((category) => (
                <Link
                  key={category.id}
                  href={`/products?category=${encodeURIComponent(category.name)}`}
                  className="flex flex-col gap-3"
                >
                  <div className="w-full aspect-square rounded-xl bg-stone border border-border flex items-center justify-center text-stone-foreground">
                    <svg width="26" height="26" viewBox="0 0 24 24" fill="none" aria-hidden="true">
                      <rect x="3" y="4" width="18" height="16" rx="2" stroke="currentColor" strokeWidth="1.3" />
                    </svg>
                  </div>
                  <span className="text-[15px] font-semibold text-ink">{category.name}</span>
                </Link>
              ))}
            </div>
          </section>
        )}

        {highlights.length > 0 && (
          <section className="pb-16 md:pb-20 flex flex-col gap-7">
            <div className="flex items-baseline justify-between flex-wrap gap-3">
              <h2 className="font-display text-2xl font-medium">Featured products</h2>
              <Link href="/products" className="text-sm font-semibold text-ink">
                View all →
              </Link>
            </div>
            <div className="grid gap-7" style={{ gridTemplateColumns: "repeat(auto-fit, minmax(230px, 1fr))" }}>
              {highlights.map((product) => (
                <ProductCard key={product.id} product={product} />
              ))}
            </div>
          </section>
        )}
      </div>
    </main>
  );
}
