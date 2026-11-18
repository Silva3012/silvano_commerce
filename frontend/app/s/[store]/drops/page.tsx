import type { Metadata } from "next";
import Link from "next/link";
import { getDrops } from "@/features/drops/api";
import { getStoreSettings } from "@/features/store-settings/api";
import { DropGrid } from "@/features/drops/DropGrid";
import { storePath } from "@/lib/store-path";

const DEFAULT_LABEL = "Drops";

async function dropsLabel(store: string): Promise<string> {
  return (await getStoreSettings(store).catch(() => null))?.dropsLabel ?? DEFAULT_LABEL;
}

export async function generateMetadata({ params }: PageProps<"/s/[store]/drops">): Promise<Metadata> {
  const { store } = await params;
  return { title: await dropsLabel(store) };
}

/**
 * Every drop with something on sale (events, launches, collections), upcoming ones first, under whatever name the
 * owner gave drops.
 */
export default async function DropsPage({ params }: PageProps<"/s/[store]/drops">) {
  const { store } = await params;
  const [drops, label] = await Promise.all([getDrops(store), dropsLabel(store)]);
  const now = new Date().getTime();

  return (
    <main className="flex-1 max-w-6xl mx-auto px-6 md:px-12 py-10 w-full">
      <h1 className="font-display text-3xl font-medium">{label}</h1>
      {/* The explanation only fits the generic name; a store that renamed drops has said what they are. */}
      {label === DEFAULT_LABEL && (
        <p className="text-ink-muted mt-2">Events, launches and collections, with what&apos;s on sale for each.</p>
      )}
      <div className="mt-10">
        {drops.length === 0 ? (
          <p className="text-ink-muted">
            Nothing coming up yet.{" "}
            <Link href={storePath(store, "/products")} className="text-ink underline">
              See all products
            </Link>
          </p>
        ) : (
          <DropGrid store={store} drops={drops} now={now} />
        )}
      </div>
    </main>
  );
}
