import { BackLink } from "@/components/layout/BackLink";
import { requireAdminToken } from "@/features/admin/require-token";
import { getStoreSettings } from "@/features/store-settings/api";
import { StoreSettingsForm } from "@/features/admin/StoreSettingsForm";
import { storePath } from "@/lib/store-path";

export default async function StoreSettingsPage({ params, searchParams }: PageProps<"/s/[store]/admin/settings">) {
  const { store } = await params;
  await requireAdminToken(store);
  const [settings, { saved }] = await Promise.all([getStoreSettings(store), searchParams]);

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href={storePath(store, "/admin")} label="Admin" />
      <h1 className="font-display text-2xl font-medium mb-2">Store settings</h1>
      <p className="text-sm text-ink-muted mb-6 max-w-lg">
        How this store presents itself to shoppers and describes itself to the AI features.
      </p>
      {saved && <p className="text-sm text-success-text mb-4">Settings saved.</p>}
      <StoreSettingsForm initial={settings} />
    </main>
  );
}
