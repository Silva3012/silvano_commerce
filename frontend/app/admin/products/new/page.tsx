import { requireAdminToken } from "@/features/admin/require-token";
import { BackLink } from "@/components/layout/BackLink";
import { getAdminCategories } from "@/features/admin/categories-api";
import { createProductAction } from "@/features/admin/actions";
import { ProductForm } from "@/features/admin/ProductForm";

export default async function NewProductPage() {
  const token = await requireAdminToken();
  const categories = await getAdminCategories(token);

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href="/admin/products" label="Products" />
      <h1 className="text-2xl font-semibold mb-6">New product</h1>
      <ProductForm action={createProductAction} categories={categories} />
    </main>
  );
}
