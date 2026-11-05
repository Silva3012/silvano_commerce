import { getRecommendations } from "@/features/ai-recommendations/api";
import { ProductCard } from "@/features/products/ProductCard";

export async function RecommendedProducts({ store, productId }: { store: string; productId: string }) {
  const products = await getRecommendations(store, productId).catch(() => []);

  if (products.length === 0) {
    return null;
  }

  return (
    <section className="pb-16 flex flex-col gap-7">
      <h2 className="font-display text-2xl font-medium">You may also like</h2>
      <div className="grid gap-7" style={{ gridTemplateColumns: "repeat(auto-fill, minmax(230px, 1fr))" }}>
        {products.map((product) => (
          <ProductCard store={store} key={product.id} product={product} />
        ))}
      </div>
    </section>
  );
}
