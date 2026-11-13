import Link from "next/link";
import { storePath } from "@/lib/store-path";
import { HomepageData } from "./types";

export function CategoriesSection({ store, categories }: HomepageData) {
  if (categories.length === 0) return null;

  return (
    <section className="pb-16 md:pb-20">
      <h2 className="font-display text-2xl font-medium mb-7">Shop by category</h2>
      {/* Categories have no images, so these are compact text tiles rather than empty image boxes. */}
      <div className="grid gap-4" style={{ gridTemplateColumns: "repeat(auto-fill, minmax(200px, 1fr))" }}>
        {categories.map((category) => (
          <Link
            key={category.id}
            href={storePath(store, `/products?category=${encodeURIComponent(category.name)}`)}
            className="flex items-center justify-between gap-3 rounded-xl border border-border bg-surface px-5 py-5 hover:border-ink"
          >
            <span className="text-[15px] font-semibold text-ink truncate">{category.name}</span>
            <span aria-hidden="true" className="text-ink-muted">→</span>
          </Link>
        ))}
      </div>
    </section>
  );
}
