import Link from "next/link";
import { connection } from "next/server";
import { TESTER_GUIDE_PATH, feedbackUrl } from "@/lib/beta";

/**
 * Shown on every page (platform, storefronts, admin) while the platform is in beta, so nobody mistakes a
 * test store for a real shop, and so testers can always find the guide and the feedback form. Set
 * BETA_BANNER=off on the frontend to remove it - no rebuild needed.
 */
export async function BetaBanner() {
  // Read the settings per request rather than baking them into pre-rendered pages at build time.
  await connection();
  if (process.env.BETA_BANNER === "off") return null;
  const feedback = feedbackUrl();

  return (
    <div role="note" className="bg-warning-bg text-warning-text text-[13px] leading-snug">
      <p className="max-w-6xl mx-auto px-6 md:px-12 py-2 text-center">
        <strong className="font-semibold">Beta</strong>
        <span aria-hidden="true"> · </span>
        This is a test version of Silvano Commerce. Payments run in PayFast&apos;s sandbox: no real money moves.{" "}
        <span className="whitespace-nowrap">
          <Link href={TESTER_GUIDE_PATH} className="font-semibold underline underline-offset-2">
            Tester guide
          </Link>
          {feedback && (
            <>
              <span aria-hidden="true"> · </span>
              <a
                href={feedback}
                target="_blank"
                rel="noopener noreferrer"
                className="font-semibold underline underline-offset-2"
              >
                Give feedback
              </a>
            </>
          )}
        </span>
      </p>
    </div>
  );
}
