import Link from "next/link";
import { BackLink } from "@/components/layout/BackLink";
import { requireAdminToken } from "@/features/admin/require-token";
import { getAdminProducts } from "@/features/admin/products-api";
import { deactivateProductAction, reactivateProductAction } from "@/features/admin/actions";

export default async function AdminProductsPage() {
  const token = await requireAdminToken();
  const products = await getAdminProducts(token);

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href="/admin" label="Admin" />
      <div className="flex items-center justify-between mb-6">
        <h1 className="text-2xl font-semibold">Products</h1>
        <Link
          href="/admin/products/new"
          className="border rounded-md px-4 py-2 text-sm hover:border-gray-400"
        >
          New product
        </Link>
      </div>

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
              </p>
            </div>
            <p className="text-sm text-gray-500">R{product.basePrice.toFixed(2)}</p>
            <Link href={`/admin/products/${product.id}/edit`} className="text-sm underline">
              Edit
            </Link>
            {product.isActive ? (
              <form action={deactivateProductAction}>
                <input type="hidden" name="id" value={product.id} />
                <button type="submit" className="text-sm text-gray-500 hover:text-red-600">
                  Deactivate
                </button>
              </form>
            ) : (
              <form action={reactivateProductAction}>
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
