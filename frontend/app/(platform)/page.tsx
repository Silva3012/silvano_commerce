import Link from "next/link";
import { getStore } from "@/features/stores/api";
import { TESTER_GUIDE_PATH } from "@/lib/beta";
import { DEMO_STORE, storePath } from "@/lib/store-path";

const FEATURES = [
  {
    title: "Your own storefront",
    body: "Products, variants, stock and a cart, at your own address. Shoppers check out without needing an account.",
  },
  {
    title: "Search that understands people",
    body: "Shoppers describe what they want in their own words; AI turns it into a search of your real catalogue.",
  },
  {
    title: "An assistant for the back office",
    body: "Ask about low stock, recent orders or sales in plain language, answered from your own data.",
  },
];

export default async function LandingPage() {
  const demo = await getStore(DEMO_STORE).catch(() => null);

  return (
    <main className="flex-1">
      <section className="max-w-6xl mx-auto px-6 md:px-12 py-16 md:py-24">
        <div className="flex flex-col gap-6 max-w-3xl">
          <span className="text-[13px] font-semibold tracking-[0.14em] uppercase text-accent">Silvano Commerce</span>
          <h1 className="font-display text-4xl md:text-5xl font-medium leading-tight">
            Open an online store in a few minutes.
          </h1>
          <p className="text-ink-muted text-[17px] leading-relaxed max-w-xl">
            Create your store, add your products, and invite your team. AI search and recommendations come built in,
            always grounded in what you actually sell.
          </p>
          <div className="flex flex-wrap items-center gap-4 mt-2">
            <Link href="/signup" className="bg-ink text-white rounded-lg px-5 py-3 font-semibold">
              Create your store
            </Link>
            {demo && (
              <Link href={storePath(demo.slug)} className="text-sm font-medium text-ink hover:text-accent">
                See a demo store →
              </Link>
            )}
          </div>
          <p className="text-sm text-ink-muted">
            Testing the beta?{" "}
            <Link href={TESTER_GUIDE_PATH} className="font-medium text-ink underline underline-offset-2 hover:text-accent">
              Start with the tester guide
            </Link>
            .
          </p>
        </div>
      </section>

      <section className="max-w-6xl mx-auto px-6 md:px-12 pb-20 grid gap-6 md:grid-cols-3">
        {FEATURES.map((feature) => (
          <div key={feature.title} className="bg-surface border border-border rounded-lg p-6 flex flex-col gap-2">
            <h2 className="font-display text-lg font-medium">{feature.title}</h2>
            <p className="text-sm text-ink-muted leading-relaxed">{feature.body}</p>
          </div>
        ))}
      </section>
    </main>
  );
}
