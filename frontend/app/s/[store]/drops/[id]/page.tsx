import { notFound } from "next/navigation";
import { getDrop } from "@/features/drops/api";
import { ProductCard } from "@/features/products/ProductCard";
import { formatDropDate } from "@/lib/drop-time";

/** A drop on the storefront: its name, date, place and description, and its products on sale. */
export default async function DropPage({ params }: PageProps<"/s/[store]/drops/[id]">) {
  const { store, id } = await params;
  const detail = await getDrop(store, id);
  if (!detail) notFound();
  const { drop, products } = detail;
  const when = [drop.startsAt && formatDropDate(drop.startsAt), drop.location].filter(Boolean).join(" · ");

  return (
    <main className="flex-1 max-w-6xl mx-auto px-6 md:px-12 py-10 w-full">
      <h1 className="font-display text-3xl font-medium">{drop.name}</h1>
      {when && <p className="text-ink-muted mt-2">{when}</p>}
      {drop.description && (
        <p className="text-[15px] leading-relaxed text-ink-muted mt-4 max-w-2xl whitespace-pre-line">{drop.description}</p>
      )}

      <div className="mt-10">
        {products.length === 0 ? (
          <p className="text-ink-muted">Nothing on sale yet.</p>
        ) : (
          <div className="grid gap-7" style={{ gridTemplateColumns: "repeat(auto-fill, minmax(230px, 1fr))" }}>
            {products.map((product) => (
              <ProductCard key={product.id} store={store} product={product} />
            ))}
          </div>
        )}
      </div>
    </main>
  );
}
