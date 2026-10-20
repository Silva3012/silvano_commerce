import Link from "next/link";
import { CartBadge } from "@/features/cart/CartBadge";

export function Header() {
  return (
    <header className="border-b">
      <nav className="max-w-5xl mx-auto px-8 py-4 flex items-center gap-6">
        <Link href="/" className="font-semibold">
          Silvano Commerce
        </Link>
        <Link href="/products" className="text-sm text-gray-600 hover:text-gray-900">
          Products
        </Link>
        <Link href="/cart" className="text-sm text-gray-600 hover:text-gray-900 flex items-center">
          Cart
          <CartBadge />
        </Link>
      </nav>
    </header>
  );
}
