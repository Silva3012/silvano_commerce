import Link from "next/link";
import { ProductCard } from "@/features/products/ProductCard";
import { storePath } from "@/lib/store-path";
import { HomepageData } from "./types";

const PER_SHELF = 4;

/** One row per category, in category order (for example Tickets, then Merchandise). Empty categories are skipped. */
export function ShelvesSection({ store, categories, products }: HomepageData) {
  const shelves = categories
    .map((category) => ({ category, items: products.filter((p) => p.categoryId === category.id) }))
    .filter((shelf) => shelf.items.length > 0);
  if (shelves.length === 0) return null;

  return (
    <>
      {shelves.map(({ category, items }) => (
        <section key={category.id} className="pb-16 md:pb-20 flex flex-col gap-7" aria-label={category.name}>
          <div className="flex items-baseline justify-between flex-wrap gap-3">
            <h2 className="font-display text-2xl font-medium">{category.name}</h2>
            {items.length > PER_SHELF && (
              <Link
                href={storePath(store, `/products?category=${encodeURIComponent(category.name)}`)}
                className="text-sm font-semibold text-ink"
              >
                View all →
              </Link>
            )}
          </div>
          <div className="grid gap-7" style={{ gridTemplateColumns: "repeat(auto-fill, minmax(230px, 1fr))" }}>
            {items.slice(0, PER_SHELF).map((product) => (
              <ProductCard store={store} key={product.id} product={product} />
            ))}
          </div>
        </section>
      ))}
    </>
  );
}
