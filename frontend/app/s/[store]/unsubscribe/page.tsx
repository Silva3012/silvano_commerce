import type { Metadata } from "next";
import Link from "next/link";
import { unsubscribeAction } from "@/features/marketing/actions";
import { getUnsubscribeInfo } from "@/features/marketing/api";
import { storePath } from "@/lib/store-path";

export const metadata: Metadata = { title: "Unsubscribe", robots: { index: false } };

/**
 * Where a marketing email's unsubscribe link lands. Opening it changes nothing (mail scanners open links); the button
 * does. Mail apps' one-click unsubscribe skips this page and posts to the API directly.
 */
export default async function UnsubscribePage({ params, searchParams }: PageProps<"/s/[store]/unsubscribe">) {
  const [{ store }, { token }] = await Promise.all([params, searchParams]);
  const shop = (
    <Link href={storePath(store, "/")} className="text-sm underline">
      Back to the shop
    </Link>
  );

  let content: React.ReactNode;
  if (token === "test") {
    content = (
      <p className="text-ink-muted">
        This came from a test email, so nothing changes. In the real emails, each person&apos;s link unsubscribes them.
      </p>
    );
  } else {
    const info = typeof token === "string" && token ? await getUnsubscribeInfo(store, token) : null;
    if (!info) {
      content = <p className="text-ink-muted">This unsubscribe link isn&apos;t valid. Try opening it from the email again.</p>;
    } else if (!info.subscribed) {
      content = (
        <p data-testid="unsubscribed">
          You&apos;re unsubscribed: {info.maskedEmail} won&apos;t get news and offers from {info.storeName} any more. You&apos;ll
          still get emails about orders you place.
        </p>
      );
    } else {
      content = (
        <form action={unsubscribeAction.bind(null, store, token as string)} className="flex flex-col gap-4 items-start">
          <p>
            Stop news and offers from {info.storeName} to {info.maskedEmail}?
          </p>
          <button type="submit" className="bg-ink text-white rounded-lg px-4 py-2 text-sm font-semibold">
            Unsubscribe
          </button>
        </form>
      );
    }
  }

  return (
    <main className="flex-1 max-w-6xl mx-auto px-6 md:px-12 py-12 w-full">
      <h1 className="font-display text-2xl font-medium mb-4">Unsubscribe</h1>
      <div className="max-w-md flex flex-col gap-6">
        {content}
        {shop}
      </div>
    </main>
  );
}
