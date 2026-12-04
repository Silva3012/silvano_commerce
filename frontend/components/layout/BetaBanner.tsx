import Link from "next/link";
import { connection } from "next/server";
import { TESTER_GUIDE_PATH, feedbackUrl } from "@/lib/beta";

/**
 * Shown on every page (platform, storefronts, admin) while the platform is in beta, so nobody mistakes a
 * test store for a real shop, and so testers can always find the guide and the feedback form. Set
 * BETA_BANNER=off on the frontend to remove it - no rebuild needed.
 *
 * Platform pages get the full amber banner. Store pages get the compact line: on a storefront the store's own
 * identity leads, so the notice stays honest without competing with it (checkout repeats it next to the button).
 */
export async function BetaBanner({ compact = false }: { compact?: boolean }) {
  // Read the settings per request rather than baking them into pre-rendered pages at build time.
  await connection();
  if (process.env.BETA_BANNER === "off") return null;
  const feedback = feedbackUrl();

  if (compact) {
    return (
      <div role="note" className="bg-stone text-ink-muted text-[12px] leading-snug border-b border-border">
        <p className="max-w-6xl mx-auto px-6 md:px-12 py-1.5 text-center">
          <span aria-hidden="true" className="mr-1.5 inline-block h-1.5 w-1.5 rounded-full bg-warning-text align-middle" />
          <strong className="font-semibold text-ink">Beta</strong>
          <span aria-hidden="true"> · </span>
          Test store: no real money moves.{" "}
          <span className="whitespace-nowrap">
            <Link href={TESTER_GUIDE_PATH} className="underline underline-offset-2 hover:text-ink">
              Tester guide
            </Link>
            {feedback && (
              <>
                <span aria-hidden="true"> · </span>
                <a
                  href={feedback}
                  target="_blank"
                  rel="noopener noreferrer"
                  className="underline underline-offset-2 hover:text-ink"
                >
                  Feedback
                </a>
              </>
            )}
          </span>
        </p>
      </div>
    );
  }

  return (
    <div role="note" className="bg-warning-bg text-warning-text text-[13px] leading-snug">
      <p className="max-w-6xl mx-auto px-6 md:px-12 py-2 text-center">
        <strong className="font-semibold">Beta</strong>
        <span aria-hidden="true"> · </span>
        This is a test version of Silvano Commerce. Payments run in test mode only: no real money moves.{" "}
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
