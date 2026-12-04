import { Suspense } from "react";
import { ChannelTracker } from "@/features/channel/ChannelTracker";
import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { Header } from "@/components/layout/Header";
import { BetaBanner } from "@/components/layout/BetaBanner";
import { StoreFooter } from "@/components/layout/StoreFooter";
import { CartProvider } from "@/features/cart/CartContext";
import { CustomerProvider } from "@/features/account/CustomerContext";
import { getCustomer } from "@/features/account/session";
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
  const customer = await getCustomer(store);

  return (
    // Keyed by store so moving between stores starts a fresh provider with that store's own cart.
    <CustomerProvider customer={customer}>
      <CartProvider key={store} store={store}>
        {/* useSearchParams needs a Suspense boundary; it renders nothing, so no fallback. */}
        <Suspense fallback={null}>
          <ChannelTracker store={store} />
        </Suspense>
        <BetaBanner compact />
        <Header store={store} customer={customer} />
        {children}
        <StoreFooter store={store} />
      </CartProvider>
    </CustomerProvider>
  );
}
