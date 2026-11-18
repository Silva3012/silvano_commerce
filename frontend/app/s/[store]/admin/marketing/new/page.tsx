import { BackLink } from "@/components/layout/BackLink";
import { AudienceOption, MarketingEmailForm } from "@/features/admin/MarketingEmailForm";
import { getAdminDrops } from "@/features/admin/drops-api";
import { getMarketingAudience } from "@/features/admin/marketing-api";
import { requireOwner } from "@/features/auth/session";
import { storePath } from "@/lib/store-path";

/** Writing a marketing email. `?drop=` starts it addressed to that drop's buyers (the drop page's "Email these buyers"). */
export default async function NewMarketingEmailPage({ params, searchParams }: PageProps<"/s/[store]/admin/marketing/new">) {
  const { store } = await params;
  const { drop } = await searchParams;
  const session = await requireOwner(store);

  const drops = await getAdminDrops(session);
  const [all, ...dropCounts] = await Promise.all([
    getMarketingAudience(session, "AllSubscribers"),
    ...drops.map((d) => getMarketingAudience(session, "DropBuyers", d.id)),
  ]);
  const audiences: AudienceOption[] = [
    { value: "all", label: "All subscribers", count: all.count },
    ...drops.map((d, i) => ({ value: d.id, label: `Buyers of ${d.name}`, count: dropCounts[i].count })),
  ];
  const initial = typeof drop === "string" && drops.some((d) => d.id === drop) ? drop : "all";

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href={storePath(store, "/admin/marketing")} label="Emails" />
      <h1 className="font-display text-2xl font-medium mb-6">New email</h1>
      <MarketingEmailForm audiences={audiences} initialAudience={initial} remainingToday={all.remainingToday} />
    </main>
  );
}
