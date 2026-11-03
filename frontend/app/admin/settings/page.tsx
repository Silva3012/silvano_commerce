import Link from "next/link";
import { requireAdminToken } from "@/features/admin/require-token";
import { getStoreSettings } from "@/features/store-settings/api";
import { StoreSettingsForm } from "@/features/admin/StoreSettingsForm";

export default async function StoreSettingsPage({ searchParams }: PageProps<"/admin/settings">) {
  await requireAdminToken();
  const [settings, { saved }] = await Promise.all([getStoreSettings(), searchParams]);

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <Link href="/admin" className="text-sm text-ink-muted">
        ← Admin
      </Link>
      <h1 className="font-display text-2xl font-medium mt-2 mb-2">Store settings</h1>
      <p className="text-sm text-ink-muted mb-6 max-w-lg">
        How this store presents itself to shoppers and describes itself to the AI features.
      </p>
      {saved && <p className="text-sm text-success-text mb-4">Settings saved.</p>}
      <StoreSettingsForm initial={settings} />
    </main>
  );
}
