import { getRecommendations } from "@/features/ai-recommendations/api";
import { ProductCard } from "@/features/products/ProductCard";

export async function RecommendedProducts({ productId }: { productId: string }) {
  const products = await getRecommendations(productId).catch(() => []);

  if (products.length === 0) {
    return null;
  }

  return (
    <section className="mt-12">
      <h2 className="text-lg font-semibold mb-4">You may also like</h2>
      <div className="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-3 gap-6">
        {products.map((product) => (
          <ProductCard key={product.id} product={product} />
        ))}
      </div>
    </section>
  );
}
