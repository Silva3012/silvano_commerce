import Link from "next/link";
import { notFound } from "next/navigation";
import { getProduct } from "@/features/products/api";
import { RecommendedProducts } from "@/features/products/RecommendedProducts";
import { VariantSelector } from "@/features/products/VariantSelector";

export default async function ProductDetailPage({ params }: PageProps<"/products/[id]">) {
  const { id } = await params;

  const product = await getProduct(id).catch((error: unknown) => {
    if (error instanceof Error && error.message.startsWith("API error 404")) {
      notFound();
    }
    throw error;
  });

  return (
    <main className="max-w-3xl mx-auto p-8">
      <Link href="/products" className="text-sm text-gray-500 hover:underline">
        ← Back to products
      </Link>
      <p className="text-sm text-gray-500 mt-4">{product.categoryName}</p>
      <h1 className="text-2xl font-semibold mt-1">{product.name}</h1>
      {product.description && (
        <p className="mt-4 text-gray-700">{product.description}</p>
      )}
      <VariantSelector
        productId={product.id}
        productName={product.name}
        variants={product.variants}
        fallbackPrice={product.basePrice}
      />
      <RecommendedProducts productId={product.id} />
    </main>
  );
}
