import Link from "next/link";
import { notFound } from "next/navigation";
import { BackLink } from "@/components/layout/BackLink";
import { MarketingProgress, audienceLabel } from "@/features/admin/MarketingProgress";
import { getMarketingEmail } from "@/features/admin/marketing-api";
import { requireOwner } from "@/features/auth/session";
import { storePath } from "@/lib/store-path";

/** One sent email: what it said, who it went to and how far sending has got. */
export default async function MarketingEmailPage({ params, searchParams }: PageProps<"/s/[store]/admin/marketing/[id]">) {
  const { store, id } = await params;
  const { sent } = await searchParams;
  const session = await requireOwner(store);
  const email = await getMarketingEmail(session, id);
  if (!email) notFound();

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href={storePath(store, "/admin/marketing")} label="Emails" />
      {sent && (
        <p className="text-sm text-success-text mb-4" role="status">
          Sending started. Emails go out gradually; refresh this page to see progress.
        </p>
      )}
      <h1 className="font-display text-2xl font-medium mb-1">{email.subject}</h1>
      <p className="text-sm text-ink-muted mb-1">
        {audienceLabel(email)} ·{" "}
        {new Date(email.createdAt).toLocaleString("en-ZA", { timeZone: "Africa/Johannesburg", dateStyle: "medium", timeStyle: "short" })}
        {email.dropId && (
          <>
            {" · "}
            <Link href={storePath(store, `/admin/drops/${email.dropId}`)} className="underline">
              View drop
            </Link>
          </>
        )}
      </p>
      <p className="mb-6">
        <MarketingProgress email={email} />
      </p>
      {email.skipped > 0 && (
        <p className="text-sm text-ink-muted mb-4 max-w-2xl">
          Skipped: people who unsubscribed after you sent this, before their copy went out.
        </p>
      )}
      {email.failed > 0 && (
        <p className="text-sm text-ink-muted mb-4 max-w-2xl">
          Failed: copies that still couldn&apos;t be sent after several tries over a few hours.
        </p>
      )}

      <h2 className="font-medium mb-2">Message</h2>
      <div className="border border-border rounded-lg bg-surface p-4 text-sm whitespace-pre-line max-w-2xl">{email.body}</div>
    </main>
  );
}
