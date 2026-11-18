import { requireAdminToken } from "@/features/admin/require-token";
import { BackLink } from "@/components/layout/BackLink";
import { getAdminInventory } from "@/features/admin/inventory-api";
import { updateStockAction } from "@/features/admin/actions";
import { storePath } from "@/lib/store-path";

const LOW_STOCK_THRESHOLD = 5;

export default async function AdminInventoryPage({ params, searchParams }: PageProps<"/s/[store]/admin/inventory">) {
  const { store } = await params;
  const { error } = await searchParams;
  const session = await requireAdminToken(store);
  const inventory = await getAdminInventory(session);

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href={storePath(store, "/admin")} label="Admin" />
      <h1 className="text-2xl font-semibold mb-6">Inventory</h1>
      {typeof error === "string" && (
        <p role="alert" className="mb-4 text-sm text-red-600">
          {error}
        </p>
      )}

      <div className="divide-y border rounded-lg">
        {inventory.map((row) => (
          <div key={row.productVariantId} className="p-4 flex items-center gap-4">
            <div className="flex-1">
              <p className="font-medium">{row.productName}</p>
              <p className="text-sm text-gray-500">
                {row.sku} &middot; {row.variantLabel}
              </p>
            </div>
            <p
              className={`text-sm w-24 ${
                row.quantity <= LOW_STOCK_THRESHOLD ? "text-red-600 font-medium" : "text-gray-500"
              }`}
            >
              {row.quantity} in stock
            </p>
            <form action={updateStockAction.bind(null, store)} className="flex items-center gap-2">
              <input type="hidden" name="productVariantId" value={row.productVariantId} />
              <input
                type="number"
                name="quantity"
                min={0}
                defaultValue={row.quantity}
                className="w-20 border rounded px-2 py-1 text-sm"
              />
              <button type="submit" className="border rounded px-3 py-1.5 text-sm hover:border-gray-400">
                Update
              </button>
            </form>
          </div>
        ))}
      </div>
    </main>
  );
}
