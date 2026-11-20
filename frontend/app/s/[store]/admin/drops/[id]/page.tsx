import Link from "next/link";
import { notFound } from "next/navigation";
import { BackLink } from "@/components/layout/BackLink";
import { ShareLinks } from "@/features/admin/ShareLinks";
import { ConfirmButton } from "@/features/admin/ConfirmButton";
import { DropForm } from "@/features/admin/DropForm";
import { getAdminDrop, getAdminDrops, getDropBuyers } from "@/features/admin/drops-api";
import { deleteDropAction, setDropProductsAction } from "@/features/admin/drops-actions";
import { getAdminProducts } from "@/features/admin/products-api";
import { requireAdmin } from "@/features/auth/session";
import { storePath } from "@/lib/store-path";

function formatDate(value: string) {
  return new Date(value).toLocaleDateString("en-ZA", { day: "numeric", month: "short", year: "numeric" });
}

/** One drop: its details, which products are in it, and who bought from it. */
export default async function AdminDropPage({ params, searchParams }: PageProps<"/s/[store]/admin/drops/[id]">) {
  const { store, id } = await params;
  const { saved } = await searchParams;
  const admin = await requireAdmin(store);
  const detail = await getAdminDrop(admin, id);
  if (!detail) notFound();
  const { drop } = detail;

  const [products, drops, buyers] = await Promise.all([getAdminProducts(admin), getAdminDrops(admin), getDropBuyers(admin, id)]);
  const dropNames = new Map(drops.map((d) => [d.id, d.name]));
  const consenting = buyers.filter((b) => b.marketingConsentAt).length;

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href={storePath(store, "/admin/drops")} label="Drops" />
      <div className="flex flex-wrap items-end justify-between gap-4 mb-6">
        <h1 className="font-display text-2xl font-medium">{drop.name}</h1>
        <Link href={storePath(store, `/drops/${drop.id}`)} className="text-sm text-ink-muted underline">
          View in store
        </Link>
      </div>

      <ShareLinks path={`/drops/${drop.id}`} title={drop.name} />

      <section className="mb-10">
        <h2 className="font-medium mb-3">Details</h2>
        {saved === "details" && <p className="text-sm text-success-text mb-3">Details saved.</p>}
        <DropForm drop={drop} />
      </section>

      <section className="mb-10">
        <h2 className="font-medium mb-1">Products</h2>
        <p className="text-sm text-ink-muted mb-3 max-w-2xl">
          Tick the products in this drop, such as its ticket types. A product can be in one drop at a time: ticking one
          that&apos;s in another drop moves it here.
        </p>
        {saved === "products" && <p className="text-sm text-success-text mb-3">Products saved.</p>}
        {products.length === 0 ? (
          <p className="text-sm text-ink-muted">
            No products yet. <Link href={storePath(store, "/admin/products/new")} className="underline">Add one</Link>.
          </p>
        ) : (
          <form action={setDropProductsAction.bind(null, store, drop.id)}>
            <ul className="divide-y divide-border border border-border rounded-lg bg-surface mb-3">
              {products.map((product) => {
                const otherDrop = product.dropId && product.dropId !== drop.id ? dropNames.get(product.dropId) : null;
                return (
                  <li key={product.id}>
                    <label className="p-3 flex flex-wrap items-center gap-3 text-sm cursor-pointer">
                      <input type="checkbox" name="productId" value={product.id} defaultChecked={product.dropId === drop.id} />
                      <span className="font-medium">{product.name}</span>
                      <span className="text-ink-muted">R{product.basePrice.toFixed(2)}</span>
                      {!product.isActive && (
                        <span className="text-xs border border-border rounded px-1.5 py-0.5 text-ink-muted">Hidden</span>
                      )}
                      {otherDrop && <span className="text-xs text-ink-muted">In {otherDrop}</span>}
                    </label>
                  </li>
                );
              })}
            </ul>
            <button type="submit" className="border border-border rounded-lg px-4 py-2 text-sm font-medium hover:border-ink">
              Save products
            </button>
          </form>
        )}
      </section>

      <section className="mb-10">
        <div className="flex flex-wrap items-end justify-between gap-4 mb-1">
          <h2 className="font-medium">Buyers</h2>
          {admin.role === "Owner" && consenting > 0 && (
            <div className="flex flex-wrap gap-3">
              <Link
                href={storePath(store, `/admin/marketing/new?drop=${drop.id}`)}
                className="bg-ink text-white rounded-lg px-4 py-2 text-sm font-semibold"
              >
                Email these buyers
              </Link>
              <a
                href={storePath(store, `/admin/drops/${drop.id}/marketing-list`)}
                className="border border-border rounded-lg px-4 py-2 text-sm font-medium hover:border-ink"
              >
                Download marketing list (CSV)
              </a>
            </div>
          )}
        </div>
        <p className="text-sm text-ink-muted mb-3 max-w-2xl">
          Everyone with a completed order for this drop&apos;s products ({buyers.length}), {consenting} of whom agreed to
          marketing. Only contact the ones who agreed: the marketing list includes only them.
        </p>
        {buyers.length === 0 ? (
          <p className="text-sm text-ink-muted">No buyers yet.</p>
        ) : (
          <div className="border border-border rounded-lg bg-surface overflow-x-auto">
            <table className="w-full text-sm">
              <thead>
                <tr className="text-left text-ink-muted border-b border-border">
                  <th className="font-medium p-3">Buyer</th>
                  <th className="font-medium p-3 text-right">Orders</th>
                  <th className="font-medium p-3 text-right">Spent</th>
                  <th className="font-medium p-3">Last order</th>
                  <th className="font-medium p-3">Marketing</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {buyers.map((buyer) => (
                  <tr key={buyer.customerId} data-testid="drop-buyer">
                    <td className="p-3">
                      <Link href={storePath(store, `/admin/customers/${buyer.customerId}`)} className="font-medium hover:underline">
                        {buyer.name}
                      </Link>
                      <p className="text-ink-muted break-all">{buyer.email}</p>
                    </td>
                    <td className="p-3 text-right">{buyer.orderCount}</td>
                    <td className="p-3 text-right whitespace-nowrap">R{buyer.spent.toFixed(2)}</td>
                    <td className="p-3 whitespace-nowrap">{formatDate(buyer.lastOrderAt)}</td>
                    <td className="p-3 whitespace-nowrap">
                      {buyer.marketingConsentAt ? (
                        <span className="text-success-text">Yes</span>
                      ) : (
                        <span className="text-ink-muted">No</span>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      <section className="border-t border-border pt-6">
        <form action={deleteDropAction.bind(null, store, drop.id)}>
          <ConfirmButton
            message={`Delete "${drop.name}"? Its products and orders stay, but they're no longer grouped and its buyer list goes.`}
            className="text-sm text-ink-muted hover:text-red-600"
          >
            Delete drop
          </ConfirmButton>
        </form>
      </section>
    </main>
  );
}
