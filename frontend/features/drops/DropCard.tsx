import Link from "next/link";
import { ProductImage } from "@/components/ProductImage";
import { dropDayAndMonth, formatDropDate } from "@/lib/drop-time";
import { storePath } from "@/lib/store-path";
import { Drop } from "@/types/drop";

/**
 * A drop on the storefront: a photo of one of its products (or its date, or just its name on a tile), its name, when
 * and where, and how many things are on sale. Links to the drop's own page.
 */
export function DropCard({ store, drop, now }: { store: string; drop: Drop; now: number }) {
  const past = drop.startsAt !== null && Date.parse(drop.startsAt) < now;
  const when = [drop.startsAt && formatDropDate(drop.startsAt), drop.location].filter(Boolean).join(" · ");
  const date = drop.startsAt ? dropDayAndMonth(drop.startsAt) : null;

  return (
    <Link href={storePath(store, `/drops/${drop.id}`)} className="block w-full text-ink" data-testid="drop-card">
      <div className={`relative ${past ? "opacity-70" : ""}`}>
        {drop.imageUrl ? (
          <ProductImage
            src={drop.imageUrl}
            alt=""
            sizes="(max-width: 600px) 100vw, 360px"
            className="aspect-[4/3] w-full rounded-lg border border-border"
          />
        ) : (
          <div className="aspect-[4/3] w-full rounded-lg bg-stone border border-border flex items-center justify-center text-stone-foreground">
            {date ? (
              <span className="flex flex-col items-center leading-none">
                <span className="font-display text-5xl font-medium">{date.day}</span>
                <span className="text-[12px] font-semibold tracking-wider uppercase mt-2">{date.month}</span>
              </span>
            ) : (
              <span className="font-display text-3xl font-medium px-6 text-center line-clamp-2">{drop.name}</span>
            )}
          </div>
        )}
        {date && drop.imageUrl && (
          <span className="absolute top-3 left-3 flex flex-col items-center leading-none rounded-md bg-surface/95 px-2.5 py-2 text-ink shadow-sm">
            <span className="font-display text-xl font-semibold">{date.day}</span>
            <span className="text-[10px] font-semibold tracking-wider uppercase mt-1">{date.month}</span>
          </span>
        )}
      </div>
      <div className="pt-3.5 flex flex-col gap-1">
        <span className="font-display text-[19px] font-medium">{drop.name}</span>
        {when && <span className="text-[14px] text-ink-muted">{when}</span>}
        <div className="flex items-center gap-2 mt-1">
          <span className="text-[13px] font-semibold">
            {drop.productCount} {drop.productCount === 1 ? "item" : "items"}
          </span>
          {past && (
            <span className="text-[11px] font-semibold px-2.5 py-1 rounded-full bg-neutral-bg text-neutral-text">Past</span>
          )}
        </div>
      </div>
    </Link>
  );
}
