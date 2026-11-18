import Link from "next/link";
import { getCategories } from "@/features/categories/api";
import { CartBadge } from "@/features/cart/CartBadge";
import { MobileNav } from "@/components/layout/MobileNav";
import { MoreMenu } from "@/components/layout/MoreMenu";
import { getStoreSettings } from "@/features/store-settings/api";
import { getDrops } from "@/features/drops/api";
import { storePath } from "@/lib/store-path";
import { CustomerProfile } from "@/types/customer";

const MAX_INLINE_CATEGORIES = 3;

export async function Header({ store, customer }: { store: string; customer: CustomerProfile | null }) {
  const [categories, settings, drops] = await Promise.all([
    getCategories(store).catch(() => []),
    getStoreSettings(store).catch(() => null),
    getDrops(store),
  ]);

  const allProducts = { href: storePath(store, "/products"), label: "All products" };
  // Only when there's a drop with something on sale, so stores that don't use drops never see the link.
  const shopLinks = drops.length > 0 ? [allProducts, { href: storePath(store, "/drops"), label: settings?.dropsLabel ?? "Drops" }] : [allProducts];
  // Sorted so which categories land inline vs. under "More" is stable - the API doesn't guarantee an order.
  const categoryLinks = [...categories].sort((a, b) => a.name.localeCompare(b.name)).map((cat) => ({
    href: storePath(store, `/products?category=${encodeURIComponent(cat.name)}`),
    label: cat.name,
  }));
  const inlineCategories = categoryLinks.slice(0, MAX_INLINE_CATEGORIES);
  const overflowCategories = categoryLinks.slice(MAX_INLINE_CATEGORIES);

  // Two-line lockup: first word large, the rest small caps underneath ("Silvano" / "COMMERCE").
  const [nameFirst, ...nameRest] = (settings?.storeName ?? "Store").split(" ");

  return (
    <header className="relative bg-surface border-b border-border">
      <div className="max-w-6xl mx-auto px-6 md:px-12 py-5 flex items-center justify-between gap-6">
        <Link href={storePath(store, "/")} className="flex flex-col leading-none text-ink shrink-0 max-w-[14rem]">
          <span className="font-display text-2xl font-semibold tracking-tight truncate">{nameFirst}</span>
          {nameRest.length > 0 && (
            <span className="text-[10px] font-semibold tracking-[0.22em] uppercase text-ink-muted mt-0.5 truncate">
              {nameRest.join(" ")}
            </span>
          )}
        </Link>

        <nav className="hidden lg:flex items-center gap-7 min-w-0">
          {[...shopLinks, ...inlineCategories].map((link) => (
            <Link
              key={link.href}
              href={link.href}
              title={link.label}
              className="min-w-0 max-w-[11rem] truncate text-[15px] font-medium text-ink"
            >
              {link.label}
            </Link>
          ))}
          {overflowCategories.length > 0 && (
            <div className="shrink-0">
              <MoreMenu links={overflowCategories} />
            </div>
          )}
        </nav>

        <div className="flex items-center gap-4 shrink-0">
          <Link
            href={storePath(store, "/cart")}
            className="flex items-center gap-2 text-ink text-[15px] font-medium"
          >
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" aria-hidden="true">
              <path d="M6 8h12l-1 12H7L6 8z" stroke="currentColor" strokeWidth="1.6" strokeLinejoin="round" />
              <path d="M9 8V6a3 3 0 0 1 6 0v2" stroke="currentColor" strokeWidth="1.6" />
            </svg>
            Cart
            <CartBadge />
          </Link>

          <Link
            href={storePath(store, customer ? "/account" : "/account/login")}
            title={customer ? customer.email : undefined}
            className="hidden sm:block max-w-[9rem] truncate text-ink text-[15px] font-medium"
          >
            {customer ? customer.name.split(" ")[0] : "Sign in"}
          </Link>

          <span className="w-px h-6 bg-border hidden sm:block" aria-hidden="true" />

          <Link
            href={storePath(store, "/admin")}
            className="hidden sm:flex items-center gap-1.5 px-3.5 py-2 rounded-full border border-border text-ink text-[13px] font-medium"
          >
            <svg width="14" height="14" viewBox="0 0 24 24" fill="none" aria-hidden="true">
              <rect x="5" y="11" width="14" height="9" rx="2" stroke="currentColor" strokeWidth="1.6" />
              <path d="M8 11V7a4 4 0 0 1 8 0v4" stroke="currentColor" strokeWidth="1.6" />
            </svg>
            Admin
          </Link>

          <MobileNav
            links={[
              ...shopLinks,
              ...categoryLinks,
              customer
                ? { href: storePath(store, "/account"), label: "My account" }
                : { href: storePath(store, "/account/login"), label: "Sign in" },
              { href: storePath(store, "/admin"), label: "Admin login" },
            ]}
          />
        </div>
      </div>
    </header>
  );
}
