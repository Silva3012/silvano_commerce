"use client";

import { useState, useSyncExternalStore } from "react";
import { useStore } from "@/lib/use-store";
import { storePath } from "@/lib/store-path";
import { taggedUrl } from "@/features/channel/channel";

// The origin never changes while the page is open, so there is nothing to subscribe to.
const noSubscription = () => () => {};

const button = "border border-border rounded-lg px-3 py-1.5 text-sm hover:border-ink";

/**
 * Links to share a product or drop, each tagged with where it's shared (?ch=whatsapp, instagram, tiktok) so orders
 * that come from it show their channel. The links point at this site's own address, read in the browser.
 */
export function ShareLinks({ path, title }: { path: string; title: string }) {
  const store = useStore();
  // The site's address is only known in the browser (it differs between local, staging and production): null while
  // rendering on the server, the real origin once hydrated.
  const origin = useSyncExternalStore(
    noSubscription,
    () => window.location.origin,
    () => null,
  );
  const [copied, setCopied] = useState<string | null>(null);

  const link = (tag: string | null) => (origin ? taggedUrl(origin, storePath(store, path), tag) : "");

  async function copy(tag: string | null, label: string) {
    try {
      await navigator.clipboard.writeText(link(tag));
      setCopied(label);
    } catch {
      setCopied(null);
    }
  }

  return (
    <section className="mb-8" data-testid="share-links">
      <h2 className="font-medium mb-1">Share</h2>
      <p className="text-xs text-ink-muted mb-3">
        Each link is tagged with where you share it, so the orders page shows which channel sells.
      </p>
      <div className="flex flex-wrap items-center gap-2">
        <a
          href={origin ? `https://wa.me/?text=${encodeURIComponent(`${title} ${link("whatsapp")}`)}` : undefined}
          target="_blank"
          rel="noopener noreferrer"
          aria-disabled={!origin}
          className={button}
          data-share-url={link("whatsapp")}
        >
          Share on WhatsApp
        </a>
        <button type="button" disabled={!origin} onClick={() => copy("instagram", "Instagram")} className={button}>
          Copy link for Instagram
        </button>
        <button type="button" disabled={!origin} onClick={() => copy("tiktok", "TikTok")} className={button}>
          Copy link for TikTok
        </button>
        <button type="button" disabled={!origin} onClick={() => copy(null, "plain")} className={button}>
          Copy link
        </button>
        {copied && (
          <span role="status" className="text-sm text-success-text">
            {copied === "plain" ? "Link copied." : `${copied} link copied.`}
          </span>
        )}
      </div>
    </section>
  );
}
