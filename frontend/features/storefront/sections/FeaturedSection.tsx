import Link from "next/link";
import { ProductCard } from "@/features/products/ProductCard";
import { storePath } from "@/lib/store-path";
import { FEATURED_COUNT, HomepageData } from "./types";

export function FeaturedSection({ store, products }: HomepageData) {
  const highlights = products.slice(0, FEATURED_COUNT);
  if (highlights.length === 0) return null;

  return (
    <section className="pb-16 md:pb-20 flex flex-col gap-7">
      <div className="flex items-baseline justify-between flex-wrap gap-3">
        <h2 className="font-display text-2xl font-medium">Featured products</h2>
        <Link href={storePath(store, "/products")} className="text-sm font-semibold text-ink">
          View all →
        </Link>
      </div>
      <div className="grid gap-7" style={{ gridTemplateColumns: "repeat(auto-fill, minmax(230px, 1fr))" }}>
        {highlights.map((product) => (
          <ProductCard store={store} key={product.id} product={product} />
        ))}
      </div>
    </section>
  );
}
