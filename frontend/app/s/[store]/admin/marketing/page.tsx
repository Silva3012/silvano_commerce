import Link from "next/link";
import { BackLink } from "@/components/layout/BackLink";
import { MarketingProgress, audienceLabel } from "@/features/admin/MarketingProgress";
import { getMarketingEmails } from "@/features/admin/marketing-api";
import { requireOwner } from "@/features/auth/session";
import { storePath } from "@/lib/store-path";

/** The owner's marketing emails to customers who agreed to news and offers, newest first. */
export default async function AdminMarketingPage({ params }: PageProps<"/s/[store]/admin/marketing">) {
  const { store } = await params;
  const session = await requireOwner(store);
  const emails = await getMarketingEmails(session);

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href={storePath(store, "/admin")} label="Admin" />
      <div className="flex flex-wrap items-end justify-between gap-4 mb-2">
        <h1 className="font-display text-2xl font-medium">Emails</h1>
        <Link href={storePath(store, "/admin/marketing/new")} className="bg-ink text-white rounded-lg px-4 py-2 text-sm font-semibold">
          New email
        </Link>
      </div>
      <p className="text-sm text-ink-muted mb-6 max-w-2xl">
        Email the customers who agreed to news and offers: all of them, or the buyers of one drop. Every email says it&apos;s
        from your store and has an unsubscribe link.
      </p>

      {emails.length === 0 ? (
        <p className="text-sm text-ink-muted">No emails sent yet.</p>
      ) : (
        <ul className="divide-y divide-border border border-border rounded-lg bg-surface">
          {emails.map((email) => (
            <li key={email.id} data-testid="marketing-email">
              <Link
                href={storePath(store, `/admin/marketing/${email.id}`)}
                className="p-4 flex flex-wrap items-center gap-4 hover:bg-stone/40"
              >
                <div className="flex-1 min-w-[200px]">
                  <p className="font-medium">{email.subject}</p>
                  <p className="text-sm text-ink-muted">
                    {audienceLabel(email)} · {new Date(email.createdAt).toLocaleString("en-ZA", { timeZone: "Africa/Johannesburg", dateStyle: "medium", timeStyle: "short" })}
                  </p>
                </div>
                <MarketingProgress email={email} />
              </Link>
            </li>
          ))}
        </ul>
      )}
    </main>
  );
}
