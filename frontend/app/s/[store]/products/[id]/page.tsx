import Link from "next/link";
import { notFound } from "next/navigation";
import { Suspense } from "react";
import { getProduct } from "@/features/products/api";
import { RecommendedProducts } from "@/features/products/RecommendedProducts";
import { VariantSelector } from "@/features/products/VariantSelector";
import { storePath } from "@/lib/store-path";
import { sortVariants } from "@/features/products/variant-order";
import { ProductImage } from "@/components/ProductImage";
import { formatDropDate } from "@/lib/drop-time";

export default async function ProductDetailPage({ params }: PageProps<"/s/[store]/products/[id]">) {
  const { store, id } = await params;

  const product = await getProduct(store, id).catch((error: unknown) => {
    if (error instanceof Error && error.message.startsWith("API error 404")) {
      notFound();
    }
    throw error;
  });

  return (
    <main className="flex-1 max-w-6xl mx-auto px-6 md:px-12 py-7 w-full">
      <div className="flex items-center gap-2 pb-6 text-[13px] text-ink-muted">
        <Link href={storePath(store, "/products")}>Shop</Link>
        <span>/</span>
        <Link href={storePath(store, `/products?category=${encodeURIComponent(product.categoryName)}`)}>
          {product.categoryName}
        </Link>
        <span>/</span>
        <span className="text-ink">{product.name}</span>
      </div>

      <div className="flex flex-wrap gap-14 pb-16">
        <div className="w-full max-w-md shrink-0">
          {product.imageUrl ? (
            <ProductImage
              src={product.imageUrl}
              alt={product.name}
              sizes="(max-width: 768px) 100vw, 448px"
              className="w-full aspect-[4/5] rounded-2xl border border-border"
              priority
            />
          ) : (
            <div className="w-full aspect-[4/5] rounded-2xl bg-stone border border-border flex flex-col items-center justify-center gap-3 text-stone-foreground">
              <svg width="56" height="56" viewBox="0 0 24 24" fill="none" aria-hidden="true">
                <rect x="3" y="4" width="18" height="16" rx="2" stroke="currentColor" strokeWidth="1.3" />
                <circle cx="8.5" cy="9.5" r="1.6" stroke="currentColor" strokeWidth="1.3" />
                <path d="M4 16l5-5 3 3 4-4 4 4" stroke="currentColor" strokeWidth="1.3" strokeLinejoin="round" strokeLinecap="round" />
              </svg>
              <span className="text-[11px] font-semibold tracking-wider uppercase">
                Image placeholder
              </span>
            </div>
          )}
        </div>

        <div className="flex-1 min-w-[280px] basis-[400px] flex flex-col gap-3">
          <span className="text-[12px] font-semibold tracking-wider uppercase text-ink-muted">
            {product.categoryName}
          </span>
          <h1 className="font-display text-3xl font-medium">{product.name}</h1>
          {product.drop && (
            <p className="text-sm text-ink-muted">
              Part of{" "}
              <Link href={storePath(store, `/drops/${product.drop.id}`)} className="text-ink underline">
                {product.drop.name}
              </Link>
              {product.drop.startsAt && ` · ${formatDropDate(product.drop.startsAt)}`}
              {product.drop.location && ` · ${product.drop.location}`}
            </p>
          )}
          {product.description && (
            <p className="text-ink-muted text-[15px] leading-relaxed">{product.description}</p>
          )}
          <VariantSelector
            productId={product.id}
            productName={product.name}
            variants={sortVariants(product.variants)}
            fallbackPrice={product.basePrice}
          />
        </div>
      </div>

      {/* The AI call takes seconds; streaming it in keeps the rest of the page from waiting on it.
          No fallback: if there turn out to be no recommendations, nothing appears and then vanishes. */}
      <Suspense fallback={null}>
        <RecommendedProducts store={store} productId={product.id} />
      </Suspense>
    </main>
  );
}
