import { requireAdminToken } from "@/features/admin/require-token";
import { BackLink } from "@/components/layout/BackLink";
import { getAdminCategories } from "@/features/admin/categories-api";
import { getAdminProduct } from "@/features/admin/products-api";
import {
  updateProductAction,
  createVariantAction,
  updateVariantAction,
  deactivateVariantAction,
  reactivateVariantAction,
} from "@/features/admin/actions";
import { ProductForm } from "@/features/admin/ProductForm";
import { ProductImageUpload } from "@/features/admin/ProductImageUpload";
import { VariantForm } from "@/features/admin/VariantForm";

export default async function EditProductPage({ params }: PageProps<"/admin/products/[id]/edit">) {
  const { id } = await params;
  const token = await requireAdminToken();
  const [product, categories] = await Promise.all([
    getAdminProduct(token, id),
    getAdminCategories(token),
  ]);

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href="/admin/products" label="Products" />
      <h1 className="text-2xl font-semibold mb-6">Edit product</h1>
      <ProductForm action={updateProductAction.bind(null, id)} categories={categories} initial={product} />

      <h2 className="text-xl font-semibold mt-12 mb-4">Image</h2>
      <ProductImageUpload productId={id} imageUrl={product.imageUrl} />

      <h2 className="text-xl font-semibold mt-12 mb-4">Variants</h2>
      <div className="divide-y border rounded-lg mb-6">
        {product.variants.length === 0 && (
          <p className="p-4 text-sm text-gray-500">No variants yet.</p>
        )}
        {product.variants.map((variant) => (
          <div key={variant.id} className="p-4">
            <div className="flex items-start gap-3">
              <VariantForm action={updateVariantAction.bind(null, id, variant.id)} initial={variant} />
              {!variant.isActive && (
                <span className="text-xs text-gray-500 border rounded px-1.5 py-0.5 mt-5">
                  Inactive
                </span>
              )}
            </div>
            {variant.isActive ? (
              <form action={deactivateVariantAction} className="mt-2">
                <input type="hidden" name="productId" value={id} />
                <input type="hidden" name="variantId" value={variant.id} />
                <button type="submit" className="text-sm text-gray-500 hover:text-red-600">
                  Deactivate variant
                </button>
              </form>
            ) : (
              <form action={reactivateVariantAction} className="mt-2">
                <input type="hidden" name="productId" value={id} />
                <input type="hidden" name="variantId" value={variant.id} />
                <button type="submit" className="text-sm font-medium text-ink hover:text-accent">
                  Reactivate variant
                </button>
              </form>
            )}
          </div>
        ))}
      </div>

      <h3 className="font-medium mb-2">Add variant</h3>
      <VariantForm action={createVariantAction.bind(null, id)} />
    </main>
  );
}
