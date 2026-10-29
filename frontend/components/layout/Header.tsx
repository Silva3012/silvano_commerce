import Link from "next/link";
import { getCategories } from "@/features/categories/api";
import { CartBadge } from "@/features/cart/CartBadge";
import { MobileNav } from "@/components/layout/MobileNav";

export async function Header() {
  const categories = await getCategories().catch(() => []);
  const navLinks = [
    { href: "/products", label: "All products" },
    ...categories.slice(0, 4).map((cat) => ({
      href: `/products?category=${encodeURIComponent(cat.name)}`,
      label: cat.name,
    })),
  ];

  return (
    <header className="bg-surface border-b border-border">
      <div className="max-w-6xl mx-auto px-6 md:px-12 py-5 flex items-center justify-between gap-6 flex-wrap">
        <Link href="/" className="flex flex-col leading-none text-ink">
          <span className="font-display text-2xl font-semibold tracking-tight">Silvano</span>
          <span className="text-[10px] font-semibold tracking-[0.22em] text-ink-muted mt-0.5">
            COMMERCE
          </span>
        </Link>

        <nav className="hidden md:flex items-center gap-9">
          {navLinks.map((link) => (
            <Link key={link.href} href={link.href} className="text-[15px] font-medium text-ink">
              {link.label}
            </Link>
          ))}
        </nav>

        <div className="flex items-center gap-4">
          <Link
            href="/cart"
            className="flex items-center gap-2 text-ink text-[15px] font-medium"
          >
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" aria-hidden="true">
              <path d="M6 8h12l-1 12H7L6 8z" stroke="currentColor" strokeWidth="1.6" strokeLinejoin="round" />
              <path d="M9 8V6a3 3 0 0 1 6 0v2" stroke="currentColor" strokeWidth="1.6" />
            </svg>
            Cart
            <CartBadge />
          </Link>

          <span className="w-px h-6 bg-border hidden sm:block" aria-hidden="true" />

          <Link
            href="/admin"
            className="hidden sm:flex items-center gap-1.5 px-3.5 py-2 rounded-full border border-border text-ink text-[13px] font-medium"
          >
            <svg width="14" height="14" viewBox="0 0 24 24" fill="none" aria-hidden="true">
              <rect x="5" y="11" width="14" height="9" rx="2" stroke="currentColor" strokeWidth="1.6" />
              <path d="M8 11V7a4 4 0 0 1 8 0v4" stroke="currentColor" strokeWidth="1.6" />
            </svg>
            Admin
          </Link>

          <MobileNav links={[...navLinks, { href: "/admin", label: "Admin login" }]} />
        </div>
      </div>
    </header>
  );
}
