import Link from "next/link";
import { BackLink } from "@/components/layout/BackLink";
import { DropForm } from "@/features/admin/DropForm";
import { getAdminDrops } from "@/features/admin/drops-api";
import { requireAdminToken } from "@/features/admin/require-token";
import { formatDropDate } from "@/lib/drop-time";
import { storePath } from "@/lib/store-path";

/** The store's drops: an event and its tickets, a launch, a collection. Each one keeps a list of who bought from it. */
export default async function AdminDropsPage({ params }: PageProps<"/s/[store]/admin/drops">) {
  const { store } = await params;
  const session = await requireAdminToken(store);
  const drops = await getAdminDrops(session);

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href={storePath(store, "/admin")} label="Admin" />
      <h1 className="font-display text-2xl font-medium mb-2">Drops</h1>
      <p className="text-sm text-ink-muted mb-6 max-w-2xl">
        A drop groups products you sell together, with an optional date and place: an event and its tickets, a
        product launch or a seasonal collection. Each drop shows who bought from it, so you can reach them next time.
      </p>

      {drops.length === 0 ? (
        <p className="text-sm text-ink-muted mb-8">No drops yet.</p>
      ) : (
        <ul className="divide-y divide-border border border-border rounded-lg bg-surface mb-10">
          {drops.map((drop) => (
            <li key={drop.id} data-testid="admin-drop">
              <Link href={storePath(store, `/admin/drops/${drop.id}`)} className="p-4 flex flex-wrap items-center gap-4 hover:bg-stone/40">
                <div className="flex-1 min-w-[200px]">
                  <p className="font-medium">{drop.name}</p>
                  <p className="text-sm text-ink-muted">
                    {[drop.startsAt && formatDropDate(drop.startsAt), drop.location].filter(Boolean).join(" · ") || "No date"}
                  </p>
                </div>
                <span className="text-sm text-ink-muted">
                  {drop.productCount} {drop.productCount === 1 ? "product" : "products"}
                </span>
              </Link>
            </li>
          ))}
        </ul>
      )}

      <h2 className="font-medium mb-3">New drop</h2>
      <DropForm />
    </main>
  );
}
