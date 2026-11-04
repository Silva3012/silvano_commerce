import { requireAdminToken } from "@/features/admin/require-token";
import { BackLink } from "@/components/layout/BackLink";
import { getAdminCategories } from "@/features/admin/categories-api";
import { createProductAction } from "@/features/admin/actions";
import { ProductForm } from "@/features/admin/ProductForm";
import { storePath } from "@/lib/store-path";

export default async function NewProductPage({ params }: PageProps<"/s/[store]/admin/products/new">) {
  const { store } = await params;
  const session = await requireAdminToken(store);
  const categories = await getAdminCategories(session);

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href={storePath(store, "/admin/products")} label="Products" />
      <h1 className="text-2xl font-semibold mb-6">New product</h1>
      <ProductForm action={createProductAction.bind(null, store)} categories={categories} />
    </main>
  );
}
