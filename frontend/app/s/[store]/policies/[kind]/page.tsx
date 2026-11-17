import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { getStorePolicy } from "@/features/store-policies/api";
import { PolicyText } from "@/features/store-policies/PolicyText";
import { getStoreSettings } from "@/features/store-settings/api";
import { isStorePolicyKind, STORE_POLICY_TITLES } from "@/types/store-policy";

export async function generateMetadata({ params }: PageProps<"/s/[store]/policies/[kind]">): Promise<Metadata> {
  const { store, kind } = await params;
  if (!isStorePolicyKind(kind)) return {};
  const settings = await getStoreSettings(store).catch(() => null);
  return { title: `${STORE_POLICY_TITLES[kind]} · ${settings?.storeName ?? "Store"}` };
}

/** A policy the store has published. Unpublished policies and unknown names are 404s. */
export default async function PolicyPage({ params }: PageProps<"/s/[store]/policies/[kind]">) {
  const { store, kind } = await params;
  if (!isStorePolicyKind(kind)) notFound();
  const policy = await getStorePolicy(store, kind);
  if (!policy) notFound();

  const updated = new Date(policy.updatedAt).toLocaleDateString("en-ZA", { day: "numeric", month: "long", year: "numeric" });

  return (
    <main className="flex-1 w-full max-w-3xl mx-auto px-6 md:px-12 py-12">
      <h1 className="font-display text-3xl font-medium mb-2">{policy.title}</h1>
      <p className="text-sm text-ink-muted mb-8">Last updated {updated}</p>
      <PolicyText body={policy.body} />
    </main>
  );
}
