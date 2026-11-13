import Link from "next/link";
import { ProductImage } from "@/components/ProductImage";
import { storePath } from "@/lib/store-path";
import { HomepageData } from "./types";

/**
 * One product the store picked, shown large (for example the next event's ticket). The product list only holds
 * what shoppers may see, so a deactivated or hidden spotlight product simply hides this section.
 */
export function SpotlightSection({ store, settings, products }: HomepageData) {
  const product = settings.spotlightProductId ? products.find((p) => p.id === settings.spotlightProductId) : undefined;
  if (!product) return null;
  const href = storePath(store, `/products/${product.id}`);

  return (
    <section className="pb-16 md:pb-20" aria-labelledby="spotlight-heading">
      <div className="flex flex-wrap items-center gap-10 rounded-2xl border border-border bg-surface p-6 md:p-10">
        {product.imageUrl && (
          <Link href={href} className="block flex-1 min-w-[240px] basis-[360px]" tabIndex={-1} aria-hidden="true">
            <ProductImage
              src={product.imageUrl}
              alt=""
              sizes="(max-width: 768px) 100vw, 480px"
              className="w-full aspect-[4/3] rounded-xl border border-border"
            />
          </Link>
        )}
        <div className="flex-1 min-w-[240px] basis-[360px] flex flex-col gap-4">
          <span className="text-[13px] font-semibold tracking-[0.14em] uppercase text-accent">{product.categoryName}</span>
          <h2 id="spotlight-heading" className="font-display text-3xl font-medium leading-tight">{product.name}</h2>
          {product.description && <p className="text-ink-muted text-[16px] leading-relaxed whitespace-pre-line">{product.description}</p>}
          <div className="flex items-center gap-4 flex-wrap mt-1">
            <Link href={href} className="inline-flex px-6 py-3 rounded-lg bg-ink text-white text-[15px] font-semibold w-fit">
              View
            </Link>
            <span className="text-[17px] font-semibold">R{product.basePrice.toFixed(2)}</span>
            {!product.isAvailable && (
              <span className="text-[11px] font-semibold px-2.5 py-1 rounded-full bg-neutral-bg text-neutral-text">Sold out</span>
            )}
          </div>
        </div>
      </div>
    </section>
  );
}
