import Link from "next/link";
import { getProducts } from "@/features/products/api";

export default async function ProductsPage() {
  const products = await getProducts();

  return (
    <main className="max-w-5xl mx-auto p-8">
      <h1 className="text-2xl font-semibold mb-6">Products</h1>
      <div className="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-3 gap-6">
        {products.map((product) => (
          <Link
            key={product.id}
            href={`/products/${product.id}`}
            className="border rounded-lg p-4 hover:border-gray-400 transition-colors"
          >
            <p className="text-sm text-gray-500">{product.categoryName}</p>
            <h2 className="font-medium">{product.name}</h2>
            <p className="text-lg mt-2">R{product.basePrice.toFixed(2)}</p>
          </Link>
        ))}
      </div>
    </main>
  );
}