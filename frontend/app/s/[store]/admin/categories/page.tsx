import { requireAdminToken } from "@/features/admin/require-token";
import { BackLink } from "@/components/layout/BackLink";
import { getAdminCategories } from "@/features/admin/categories-api";
import { deactivateCategoryAction, reactivateCategoryAction } from "@/features/admin/actions";
import { CategoryForm } from "@/features/admin/CategoryForm";
import { storePath } from "@/lib/store-path";

export default async function AdminCategoriesPage({ params }: PageProps<"/s/[store]/admin/categories">) {
  const { store } = await params;
  const session = await requireAdminToken(store);
  const categories = await getAdminCategories(session);

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href={storePath(store, "/admin")} label="Admin" />
      <h1 className="text-2xl font-semibold mb-6">Categories</h1>

      <div className="divide-y border rounded-lg mb-6">
        {categories.map((category) => (
          <div key={category.id} className="p-4 flex items-center gap-4">
            <div className="flex-1">
              <p className="font-medium">
                {category.name}
                {!category.isActive && (
                  <span className="ml-2 text-xs text-gray-500 border rounded px-1.5 py-0.5">
                    Inactive
                  </span>
                )}
              </p>
              {category.description && (
                <p className="text-sm text-gray-500">{category.description}</p>
              )}
            </div>
            {category.isActive ? (
              <form action={deactivateCategoryAction.bind(null, store)}>
                <input type="hidden" name="id" value={category.id} />
                <button type="submit" className="text-sm text-gray-500 hover:text-red-600">
                  Deactivate
                </button>
              </form>
            ) : (
              <form action={reactivateCategoryAction.bind(null, store)}>
                <input type="hidden" name="id" value={category.id} />
                <button type="submit" className="text-sm font-medium text-ink hover:text-accent">
                  Reactivate
                </button>
              </form>
            )}
          </div>
        ))}
      </div>

      <h2 className="font-medium mb-2">Add category</h2>
      <CategoryForm />
    </main>
  );
}
