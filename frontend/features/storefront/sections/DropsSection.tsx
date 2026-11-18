import Link from "next/link";
import { DropGrid } from "@/features/drops/DropGrid";
import { storePath } from "@/lib/store-path";
import { HomepageData } from "./types";

const SHOWN = 3;

/** The store's next drops (upcoming first), with a link to all of them. Hidden when there are none. */
export function DropsSection({ store, settings, drops, now }: HomepageData) {
  if (drops.length === 0) return null;

  return (
    <section className="pb-16 md:pb-20 flex flex-col gap-7" aria-labelledby="drops-heading">
      <div className="flex items-baseline justify-between flex-wrap gap-3">
        <h2 id="drops-heading" className="font-display text-2xl font-medium">{settings.dropsLabel}</h2>
        {drops.length > SHOWN && (
          <Link href={storePath(store, "/drops")} className="text-sm font-semibold text-ink">
            View all →
          </Link>
        )}
      </div>
      <DropGrid store={store} drops={drops.slice(0, SHOWN)} now={now} />
    </section>
  );
}
