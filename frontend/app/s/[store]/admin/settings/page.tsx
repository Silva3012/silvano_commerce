import { BackLink } from "@/components/layout/BackLink";
import { requireOwner } from "@/features/auth/session";
import { getStoreSettings } from "@/features/store-settings/api";
import { getAdminProducts } from "@/features/admin/products-api";
import { HomepageLayoutForm } from "@/features/admin/HomepageLayoutForm";
import { StoreContactForm } from "@/features/admin/StoreContactForm";
import { StoreFulfilmentForm } from "@/features/admin/StoreFulfilmentForm";
import { StoreSettingsForm } from "@/features/admin/StoreSettingsForm";
import { storePath } from "@/lib/store-path";

export default async function StoreSettingsPage({ params, searchParams }: PageProps<"/s/[store]/admin/settings">) {
  const { store } = await params;
  const session = await requireOwner(store);
  const [settings, products, { saved, layoutSaved, contactSaved, fulfilmentSaved }] = await Promise.all([
    getStoreSettings(store),
    getAdminProducts(session),
    searchParams,
  ]);

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href={storePath(store, "/admin")} label="Admin" />
      <h1 className="font-display text-2xl font-medium mb-2">Store settings</h1>
      <p className="text-sm text-ink-muted mb-6 max-w-lg">
        How this store presents itself to shoppers and describes itself to the AI features.
      </p>
      {saved && <p className="text-sm text-success-text mb-4">Settings saved.</p>}
      <StoreSettingsForm initial={settings} />

      <h2 id="contact" className="font-display text-xl font-medium mt-12 mb-2">Contact details</h2>
      <p className="text-sm text-ink-muted mb-6 max-w-lg">
        Shown in your store&apos;s footer so shoppers can reach you. Every field is optional; leave one empty to hide it.
      </p>
      {contactSaved && <p className="text-sm text-success-text mb-4">Contact details saved.</p>}
      <StoreContactForm initial={settings.contact} />

      <h2 id="fulfilment" className="font-display text-xl font-medium mt-12 mb-2">Collection and delivery</h2>
      <p className="text-sm text-ink-muted mb-6 max-w-lg">
        How shoppers can get their orders. You arrange collection and delivery yourself; checkout only asks which they
        want and, for delivery, where to.
      </p>
      {fulfilmentSaved && <p className="text-sm text-success-text mb-4">Collection and delivery saved.</p>}
      <StoreFulfilmentForm initial={settings.fulfilment} />

      <h2 id="homepage-layout" className="font-display text-xl font-medium mt-12 mb-2">Homepage layout</h2>
      <p className="text-sm text-ink-muted mb-6 max-w-lg">
        Choose what your homepage shows and in which order. &quot;Events &amp; media&quot; suits a store selling tickets
        and merchandise with videos; &quot;Retail&quot; is the standard shop layout.
      </p>
      {layoutSaved && <p className="text-sm text-success-text mb-4">Homepage layout saved.</p>}
      <HomepageLayoutForm
        initialSections={settings.homepageSections}
        initialSpotlightProductId={settings.spotlightProductId}
        initialHeroProductId={settings.heroProductId}
        initialDropsLabel={settings.dropsLabel}
        products={products.map((p) => ({ id: p.id, name: p.name, isActive: p.isActive, hasImage: !!p.imageUrl }))}
      />
    </main>
  );
}
