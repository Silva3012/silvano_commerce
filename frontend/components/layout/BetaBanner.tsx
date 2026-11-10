import { connection } from "next/server";

/**
 * Shown on every page (platform, storefronts, admin) while the platform is in beta, so nobody mistakes a
 * test store for a real shop. Set BETA_BANNER=off on the frontend to remove it - no rebuild needed.
 */
export async function BetaBanner() {
  // Read the setting per request rather than baking it into pre-rendered pages at build time.
  await connection();
  if (process.env.BETA_BANNER === "off") return null;

  return (
    <div role="note" className="bg-warning-bg text-warning-text text-[13px] leading-snug">
      <p className="max-w-6xl mx-auto px-6 md:px-12 py-2 text-center">
        <strong className="font-semibold">Beta</strong>
        <span aria-hidden="true"> · </span>
        This is a test version of Silvano Commerce. Orders are test orders and no payment is taken.
      </p>
    </div>
  );
}
