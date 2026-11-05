import Link from "next/link";
import { BackLink } from "@/components/layout/BackLink";
import { requireAdminToken } from "@/features/admin/require-token";
import { getAdminProducts } from "@/features/admin/products-api";
import { getAdminCategories } from "@/features/admin/categories-api";
import { deactivateProductAction, reactivateProductAction } from "@/features/admin/actions";
import { storePath } from "@/lib/store-path";

export default async function AdminProductsPage({ params, searchParams }: PageProps<"/s/[store]/admin/products">) {
  const { store } = await params;
  const session = await requireAdminToken(store);
  const [products, categories, { error }] = await Promise.all([
    getAdminProducts(session),
    getAdminCategories(session),
    searchParams,
  ]);
  const inactiveCategoryIds = new Set(categories.filter((c) => !c.isActive).map((c) => c.id));

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href={storePath(store, "/admin")} label="Admin" />
      <div className="flex items-center justify-between mb-6">
        <h1 className="text-2xl font-semibold">Products</h1>
        <Link
          href={storePath(store, "/admin/products/new")}
          className="border rounded-md px-4 py-2 text-sm hover:border-gray-400"
        >
          New product
        </Link>
      </div>

      {typeof error === "string" && (
        <p role="alert" className="mb-4 rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700">
          {error}
        </p>
      )}

      <div className="divide-y border rounded-lg">
        {products.map((product) => (
          <div key={product.id} className="p-4 flex items-center gap-4">
            <div className="flex-1">
              <p className="text-sm text-gray-500">{product.categoryName}</p>
              <p className="font-medium">
                {product.name}
                {!product.isActive && (
                  <span className="ml-2 text-xs text-gray-500 border rounded px-1.5 py-0.5">
                    Inactive
                  </span>
                )}
                {product.isActive && inactiveCategoryIds.has(product.categoryId) && (
                  <span
                    className="ml-2 text-xs text-warning-text bg-warning-bg rounded px-1.5 py-0.5"
                    title="Active, but not shown on the store because its category is inactive."
                  >
                    Hidden: category inactive
                  </span>
                )}
              </p>
            </div>
            <p className="text-sm text-gray-500">R{product.basePrice.toFixed(2)}</p>
            <Link href={storePath(store, `/admin/products/${product.id}/edit`)} className="text-sm underline">
              Edit
            </Link>
            {product.isActive ? (
              <form action={deactivateProductAction.bind(null, store)}>
                <input type="hidden" name="id" value={product.id} />
                <button type="submit" className="text-sm text-gray-500 hover:text-red-600">
                  Deactivate
                </button>
              </form>
            ) : (
              <form action={reactivateProductAction.bind(null, store)}>
                <input type="hidden" name="id" value={product.id} />
                <button type="submit" className="text-sm font-medium text-ink hover:text-accent">
                  Reactivate
                </button>
              </form>
            )}
          </div>
        ))}
      </div>
    </main>
  );
}
