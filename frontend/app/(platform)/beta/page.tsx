import type { Metadata } from "next";
import Link from "next/link";
import { getStore } from "@/features/stores/api";
import { feedbackUrl } from "@/lib/beta";
import { DEMO_STORE, storePath } from "@/lib/store-path";

export const metadata: Metadata = {
  title: "Tester guide · Silvano Commerce",
  description: "What to try in the Silvano Commerce beta, and what to tell us.",
};

const STEPS: { title: string; body: string }[] = [
  {
    title: "Browse the demo store",
    body: "Look around a finished store. Try the search box in your own words, like \"a linen dress in a medium under R1000\", and check the \"You may also like\" suggestions on a product.",
  },
  {
    title: "Create your own store",
    body: "Sign up with your shop's name and the web address you'd like. We'll email you a link to confirm; it can land in spam the first time.",
  },
  {
    title: "Make it yours",
    body: "In Admin → Store settings, set your shop's name, the homepage text, and one line describing what you sell. The AI features use that description.",
  },
  {
    title: "Add your products",
    body: "Create a few categories and products, upload a photo, add variants (colour, size and so on) with their own prices, and set the stock. On a new product, try \"Draft with AI\": describe it, add a photo, or both, and check what it fills in before saving.",
  },
  {
    title: "Place a test order",
    body: "Shop your own store like a customer and check out, once for collection and once with a delivery address. With no payments set up, nothing is paid. You'll get the shopper's confirmation email, and the owner's new-order alert with where to deliver. In Store settings, choose whether you offer collection, delivery or both. Then on the admin order, mark it ready for collection or shipped (with a tracking number): the shopper gets an email with a link to follow the order. Share a product from its admin page (WhatsApp, Instagram or TikTok) and the orders page shows which channel sells.",
  },
  {
    title: "Take a test payment",
    body: "In Admin → Payments, connect your own test account with PayFast (a free sandbox account at sandbox.payfast.co.za, with a Salt Passphrase set under its Settings) or Yoco (your test secret key, starting sk_test_), or both. Check out again: with both connected you choose how to pay, you pay on that gateway's test page, and the order shows as paid once the gateway confirms. Cancel on the payment page once too, and see the stock come back.",
  },
  {
    title: "Run the store",
    body: "Update the order's status, adjust stock, and ask the AI assistant questions like \"Which products are low in stock?\" or \"How are sales going?\"",
  },
  {
    title: "Invite your team",
    body: "In Admin → Team, invite someone as staff. They can manage products, stock and orders, but not your settings or team.",
  },
  {
    title: "Try it as a shopper",
    body: "Create a customer account on a store with the email you ordered with, and see your order history appear.",
  },
];

const REPORT: string[] = [
  "What you were trying to do, and where (the page or store address helps).",
  "What happened, and what you expected to happen instead.",
  "Anything confusing, slow, or missing for the way your business works.",
  "A screenshot, and which device and browser you were using, if something looked wrong.",
  "The one thing that would stop you from using this for your shop today.",
];

const GOOD_TO_KNOW: string[] = [
  "Nothing is real money: payments only run in test mode (PayFast's sandbox, Yoco's test keys), and stores without payments set up take test orders.",
  "Shoppers choose collection or delivery, but you arrange delivery yourself: there are no delivery fees or couriers in the platform yet.",
  "Emails come from a DoNotReply address and can land in spam.",
  "After a quiet spell the site can take a few seconds to wake up. If a page is slow the first time, give it a moment.",
  "Products have one photo each for now.",
  "Please don't enter real customer details or anything sensitive. Beta stores may be cleared before the platform launches.",
];

export default async function TesterGuidePage() {
  const [demo, feedback] = [await getStore(DEMO_STORE).catch(() => null), feedbackUrl()];

  return (
    <main className="flex-1">
      <section className="max-w-6xl mx-auto px-6 md:px-12 pt-14 pb-10">
        <div className="flex flex-col gap-5 max-w-2xl">
          <span className="text-[13px] font-semibold tracking-[0.14em] uppercase text-accent">Beta tester guide</span>
          <h1 className="font-display text-4xl md:text-5xl font-medium leading-tight">Thanks for testing Silvano Commerce.</h1>
          <p className="text-ink-muted text-[17px] leading-relaxed">
            Silvano Commerce lets you open an online store in a few minutes, with AI search and suggestions for your
            shoppers and an AI assistant for running the shop. It&apos;s in beta: we want to hear what works, what
            doesn&apos;t, and what&apos;s missing for your business. It takes about 20 minutes to try the main things.
          </p>
          <div className="flex flex-wrap items-center gap-3 mt-1">
            <Link href="/signup" className="bg-ink text-white rounded-lg px-5 py-3 font-semibold">
              Create your test store
            </Link>
            {demo && (
              <Link href={storePath(demo.slug)} className="border border-border rounded-lg px-5 py-3 font-semibold bg-surface">
                See the demo store
              </Link>
            )}
            {feedback && (
              <a
                href={feedback}
                target="_blank"
                rel="noopener noreferrer"
                className="border border-border rounded-lg px-5 py-3 font-semibold bg-surface"
              >
                Give feedback
              </a>
            )}
          </div>
        </div>
      </section>

      <section className="max-w-6xl mx-auto px-6 md:px-12 pb-12">
        <h2 className="font-display text-2xl font-medium mb-5">What to try</h2>
        <ol className="grid gap-4 md:grid-cols-2">
          {STEPS.map((step, i) => (
            <li key={step.title} className="bg-surface border border-border rounded-lg p-5 flex gap-4">
              <span className="font-display text-xl text-accent leading-none mt-0.5">{i + 1}</span>
              <div className="flex flex-col gap-1.5">
                <h3 className="font-semibold">{step.title}</h3>
                <p className="text-sm text-ink-muted leading-relaxed">{step.body}</p>
              </div>
            </li>
          ))}
        </ol>
      </section>

      <section className="max-w-6xl mx-auto px-6 md:px-12 pb-12 grid gap-8 md:grid-cols-2">
        <div>
          <h2 className="font-display text-2xl font-medium mb-4">What to tell us</h2>
          <ul className="flex flex-col gap-2.5 text-[15px] text-ink-muted leading-relaxed list-disc pl-5">
            {REPORT.map((line) => (
              <li key={line}>{line}</li>
            ))}
          </ul>
          {feedback && (
            <a
              href={feedback}
              target="_blank"
              rel="noopener noreferrer"
              className="inline-block mt-5 bg-ink text-white rounded-lg px-5 py-3 font-semibold"
            >
              Give feedback
            </a>
          )}
        </div>
        <div>
          <h2 className="font-display text-2xl font-medium mb-4">Good to know</h2>
          <ul className="flex flex-col gap-2.5 text-[15px] text-ink-muted leading-relaxed list-disc pl-5">
            {GOOD_TO_KNOW.map((line) => (
              <li key={line}>{line}</li>
            ))}
          </ul>
        </div>
      </section>
    </main>
  );
}
