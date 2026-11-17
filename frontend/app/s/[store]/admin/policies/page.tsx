import Link from "next/link";
import { BackLink } from "@/components/layout/BackLink";
import { ConfirmButton } from "@/features/admin/ConfirmButton";
import { PolicyEditor } from "@/features/admin/PolicyEditor";
import { removePolicyAction } from "@/features/admin/policy-actions";
import { requireOwner } from "@/features/auth/session";
import { getStorePolicy } from "@/features/store-policies/api";
import { storePath } from "@/lib/store-path";
import { STORE_POLICY_KINDS, STORE_POLICY_TITLES } from "@/types/store-policy";

const descriptions = {
  privacy: "What personal information you collect from shoppers and why. POPIA requires one wherever you collect it.",
  returns: "How shoppers return items and get refunds, including their 7-day cooling-off right for online orders.",
  terms: "The terms of sale: orders, prices, delivery and which law applies.",
};

/** The owner's policy pages. Each is shown on the storefront, and linked from the footer and checkout, once published. */
export default async function PoliciesPage({ params, searchParams }: PageProps<"/s/[store]/admin/policies">) {
  const { store } = await params;
  await requireOwner(store);
  const [{ saved, removed }, policies] = await Promise.all([
    searchParams,
    Promise.all(STORE_POLICY_KINDS.map((kind) => getStorePolicy(store, kind))),
  ]);
  const missing = STORE_POLICY_KINDS.filter((_, i) => !policies[i]);

  return (
    <main className="max-w-3xl mx-auto px-8 py-12">
      <BackLink href={storePath(store, "/admin")} label="Admin" />
      <h1 className="font-display text-2xl font-medium mb-2">Policies</h1>
      <p className="text-sm text-ink-muted mb-4 max-w-xl">
        Online stores in South Africa need to show shoppers their privacy policy, returns policy and terms of sale.
        Each one appears on your store, in its footer and at checkout once you publish it.
      </p>
      <p className="text-sm rounded-lg bg-warning-bg text-warning-text px-3 py-2 mb-6 max-w-xl">
        The templates are a starting point, not legal advice. Read them carefully, fill in the parts in [square
        brackets], and check them with a legal adviser if you&apos;re unsure.
      </p>
      {missing.length > 0 && (
        <p className="text-sm mb-8">
          Not published yet: {missing.map((kind) => STORE_POLICY_TITLES[kind]).join(", ")}.
        </p>
      )}

      <div className="flex flex-col gap-12">
        {STORE_POLICY_KINDS.map((kind, i) => {
          const policy = policies[i];
          return (
            <section key={kind} id={kind} aria-labelledby={`${kind}-heading`} className="flex flex-col gap-3">
              <div className="flex flex-wrap items-baseline justify-between gap-3">
                <h2 id={`${kind}-heading`} className="font-display text-xl font-medium">
                  {STORE_POLICY_TITLES[kind]}
                </h2>
                {policy ? (
                  <span className="text-xs font-semibold px-2.5 py-1 rounded-full bg-success-bg text-success-text">
                    Published
                  </span>
                ) : (
                  <span className="text-xs font-semibold px-2.5 py-1 rounded-full bg-neutral-bg text-neutral-text">
                    Not published
                  </span>
                )}
              </div>
              <p className="text-sm text-ink-muted">{descriptions[kind]}</p>
              {saved === kind && <p className="text-sm text-success-text">Published.</p>}
              {removed === kind && <p className="text-sm text-success-text">Removed from your store.</p>}
              <PolicyEditor key={policy?.updatedAt ?? "new"} kind={kind} title={STORE_POLICY_TITLES[kind]} initialBody={policy?.body ?? ""} />
              {policy && (
                <div className="flex flex-wrap items-center gap-4 text-sm">
                  <Link href={storePath(store, `/policies/${kind}`)} className="underline">
                    View on your store
                  </Link>
                  <form action={removePolicyAction.bind(null, store)}>
                    <input type="hidden" name="kind" value={kind} />
                    <ConfirmButton
                      message={`Remove the ${STORE_POLICY_TITLES[kind].toLowerCase()} from your store?`}
                      className="text-ink-muted hover:text-red-600"
                    >
                      Remove from store
                    </ConfirmButton>
                  </form>
                </div>
              )}
            </section>
          );
        })}
      </div>
    </main>
  );
}
