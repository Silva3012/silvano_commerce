import Link from "next/link";
import { getProducts } from "@/features/products/api";
import { getCategories } from "@/features/categories/api";
import { ProductCard } from "@/features/products/ProductCard";
import { storePath } from "@/lib/store-path";

export default async function ProductsPage({ params, searchParams }: PageProps<"/s/[store]/products">) {
  const { store } = await params;
  const { category } = await searchParams;
  const selectedCategory = typeof category === "string" ? category : undefined;

  const [products, categories] = await Promise.all([
    getProducts(store, { category: selectedCategory }),
    getCategories(store),
  ]);

  return (
    <main className="flex-1 max-w-6xl mx-auto px-6 md:px-12 py-10 w-full">
      <div className="flex items-end justify-between flex-wrap gap-4 pb-7">
        <div className="flex flex-col gap-1.5">
          <h1 className="font-display text-[34px] font-medium">All Products</h1>
          <span className="text-sm text-ink-muted">
            {products.length} product{products.length === 1 ? "" : "s"}
          </span>
        </div>
      </div>

      <div className="flex items-center gap-3 flex-wrap pb-8 mb-8 border-b border-border">
        <Link
          href={storePath(store, "/products")}
          className={`px-4 py-2 rounded-full text-sm font-semibold ${
            !selectedCategory ? "bg-ink text-white" : "border border-border text-ink"
          }`}
        >
          All
        </Link>
        {categories.map((cat) => (
          <Link
            key={cat.id}
            href={storePath(store, `/products?category=${encodeURIComponent(cat.name)}`)}
            className={`px-4 py-2 rounded-full text-sm font-semibold ${
              selectedCategory === cat.name ? "bg-ink text-white" : "border border-border text-ink"
            }`}
          >
            {cat.name}
          </Link>
        ))}
      </div>

      {products.length === 0 ? (
        <p className="text-ink-muted">No products match this filter.</p>
      ) : (
        <div className="grid gap-7" style={{ gridTemplateColumns: "repeat(auto-fill, minmax(230px, 1fr))" }}>
          {products.map((product) => (
            <ProductCard store={store} key={product.id} product={product} />
          ))}
        </div>
      )}
    </main>
  );
}
