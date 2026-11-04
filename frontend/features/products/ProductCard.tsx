import Link from "next/link";
import { Product } from "@/types/product";
import { storePath } from "@/lib/store-path";

export function ProductCard({ store, product }: { store: string; product: Product }) {
  return (
    <Link href={storePath(store, `/products/${product.id}`)} className="block w-full text-ink">
      {product.imageUrl ? (
        // eslint-disable-next-line @next/next/no-img-element -- remote blob storage URLs, not a local/optimizable asset
        <img
          src={product.imageUrl}
          alt={product.name}
          className={`aspect-[4/5] w-full rounded-lg border border-border object-cover ${
            product.isAvailable ? "" : "opacity-55"
          }`}
        />
      ) : (
        <div
          className={`aspect-[4/5] w-full rounded-lg bg-stone border border-border flex flex-col items-center justify-center gap-2.5 ${
            product.isAvailable ? "" : "opacity-55"
          }`}
        >
          <svg width="40" height="40" viewBox="0 0 24 24" fill="none" aria-hidden="true">
            <rect x="3" y="4" width="18" height="16" rx="2" stroke="currentColor" strokeWidth="1.4" className="text-stone-foreground" />
            <circle cx="8.5" cy="9.5" r="1.6" stroke="currentColor" strokeWidth="1.4" className="text-stone-foreground" />
            <path d="M4 16l5-5 3 3 4-4 4 4" stroke="currentColor" strokeWidth="1.4" strokeLinejoin="round" strokeLinecap="round" className="text-stone-foreground" />
          </svg>
          <span className="text-[10px] font-semibold tracking-wider uppercase text-stone-foreground">
            Image placeholder
          </span>
        </div>
      )}
      <div className="pt-3.5 flex flex-col gap-1">
        <span className="text-[11px] font-semibold tracking-wider uppercase text-ink-muted">
          {product.categoryName}
        </span>
        <span className="font-display text-[17px] font-medium">{product.name}</span>
        <div className="flex items-center justify-between mt-1.5">
          <span className="text-[15px] font-semibold">R{product.basePrice.toFixed(2)}</span>
          {!product.isAvailable && (
            <span className="text-[11px] font-semibold px-2.5 py-1 rounded-full bg-neutral-bg text-neutral-text">
              Out of stock
            </span>
          )}
        </div>
      </div>
    </Link>
  );
}
