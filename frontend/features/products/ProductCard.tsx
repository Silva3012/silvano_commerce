import Link from "next/link";
import { Product } from "@/types/product";

export function ProductCard({ product }: { product: Product }) {
  return (
    <Link
      href={`/products/${product.id}`}
      className="border rounded-lg p-4 hover:border-gray-400 transition-colors"
    >
      <p className="text-sm text-gray-500">{product.categoryName}</p>
      <h2 className="font-medium">{product.name}</h2>
      <p className="text-lg mt-2">R{product.basePrice.toFixed(2)}</p>
      <p className="text-xs mt-1 text-gray-500">
        {product.isAvailable ? "In stock" : "Out of stock"}
      </p>
    </Link>
  );
}
