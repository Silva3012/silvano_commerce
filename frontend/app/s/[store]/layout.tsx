import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { Header } from "@/components/layout/Header";
import { CartProvider } from "@/features/cart/CartContext";
import { getStore } from "@/features/stores/api";
import { getStoreSettings } from "@/features/store-settings/api";

export async function generateMetadata({ params }: LayoutProps<"/s/[store]">): Promise<Metadata> {
  const { store } = await params;
  const settings = await getStoreSettings(store).catch(() => null);
  return {
    title: settings?.storeName ?? "Store",
    description: settings?.heroSubtext,
  };
}

export default async function StoreLayout({ children, params }: LayoutProps<"/s/[store]">) {
  const { store } = await params;
  // Unknown or not-yet-active stores get a 404 rather than a half-rendered page of API errors.
  if (!(await getStore(store))) notFound();

  return (
    // Keyed by store so moving between stores starts a fresh provider with that store's own cart.
    <CartProvider key={store} store={store}>
      <Header store={store} />
      {children}
    </CartProvider>
  );
}
