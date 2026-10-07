import { getProducts } from "@/features/products/api";
import { getCategories } from "@/features/categories/api";
import { ProductCard } from "@/features/products/ProductCard";

export default async function ProductsPage({ searchParams }: PageProps<"/products">) {
  const { category } = await searchParams;
  const selectedCategory = typeof category === "string" ? category : undefined;

  const [products, categories] = await Promise.all([
    getProducts({ category: selectedCategory }),
    getCategories(),
  ]);

  return (
    <main className="max-w-5xl mx-auto p-8">
      <h1 className="text-2xl font-semibold mb-6">Products</h1>

      <form method="get" className="mb-6 flex items-center gap-2">
        <label htmlFor="category" className="text-sm text-gray-600">
          Category
        </label>
        <select
          id="category"
          name="category"
          defaultValue={selectedCategory ?? ""}
          className="border rounded-md px-2 py-1 text-sm"
        >
          <option value="">All categories</option>
          {categories.map((cat) => (
            <option key={cat.id} value={cat.name}>
              {cat.name}
            </option>
          ))}
        </select>
        <button type="submit" className="border rounded-md px-3 py-1 text-sm hover:border-gray-400">
          Apply
        </button>
      </form>

      {products.length === 0 ? (
        <p className="text-gray-500">No products match this filter.</p>
      ) : (
        <div className="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-3 gap-6">
          {products.map((product) => (
            <ProductCard key={product.id} product={product} />
          ))}
        </div>
      )}
    </main>
  );
}
