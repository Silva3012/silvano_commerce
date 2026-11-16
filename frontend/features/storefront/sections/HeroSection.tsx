import Link from "next/link";
import { ProductImage } from "@/components/ProductImage";
import { storePath } from "@/lib/store-path";
import { FEATURED_COUNT, HomepageData } from "./types";

export function HeroSection({ store, settings, products }: HomepageData) {
  // The hero shows one of the store's own photos: the product the owner chose, if shoppers can see it and it has a
  // photo (the list only holds visible products). Otherwise, preferably a product not already in "Featured", so
  // the same picture doesn't appear twice. Stores without photos keep the placeholder.
  const chosen = settings.heroProductId ? products.find((p) => p.id === settings.heroProductId && p.imageUrl) : undefined;
  const heroProduct =
    chosen ?? products.slice(FEATURED_COUNT).find((p) => p.imageUrl) ?? products.find((p) => p.imageUrl);

  return (
    <section className="flex flex-wrap items-center gap-14 py-16 md:py-24">
      <div className="flex-1 min-w-[280px] basis-[440px] flex flex-col gap-6">
        <span className="text-[13px] font-semibold tracking-[0.14em] uppercase text-accent">
          {settings.heroEyebrow}
        </span>
        <h1 className="font-display text-4xl md:text-5xl font-medium leading-tight max-w-md">
          {settings.heroHeadline}
        </h1>
        <p className="text-ink-muted text-[17px] leading-relaxed max-w-md">
          {settings.heroSubtext}
        </p>
        <form action={storePath(store, "/search")} method="get" className="flex gap-2 max-w-md mt-2">
          <input
            type="text"
            name="q"
            placeholder={settings.searchPlaceholder}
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
          href={storePath(store, "/products")}
          className="inline-flex items-center gap-2 mt-1 px-6 py-3 rounded-lg bg-ink text-white text-[15px] font-semibold w-fit"
        >
          Browse all products
        </Link>
      </div>

      <div className="flex-1 min-w-[280px] basis-[440px]">
        {heroProduct?.imageUrl ? (
          <Link href={storePath(store, `/products/${heroProduct.id}`)} className="block" title={heroProduct.name}>
            <ProductImage
              src={heroProduct.imageUrl}
              alt={heroProduct.name}
              sizes="(max-width: 768px) 100vw, 500px"
              className="w-full aspect-[4/3] rounded-2xl border border-border"
              imageClassName="object-top"
              priority
            />
          </Link>
        ) : (
          <div className="w-full aspect-[4/3] rounded-2xl bg-stone border border-border flex flex-col items-center justify-center gap-3 text-stone-foreground">
            <svg width="56" height="56" viewBox="0 0 24 24" fill="none" aria-hidden="true">
              <rect x="3" y="4" width="18" height="16" rx="2" stroke="currentColor" strokeWidth="1.3" />
              <circle cx="8.5" cy="9.5" r="1.6" stroke="currentColor" strokeWidth="1.3" />
              <path d="M4 16l5-5 3 3 4-4 4 4" stroke="currentColor" strokeWidth="1.3" strokeLinejoin="round" strokeLinecap="round" />
            </svg>
            <span className="text-[11px] font-semibold tracking-wider uppercase">
              Hero image placeholder
            </span>
          </div>
        )}
      </div>
    </section>
  );
}
