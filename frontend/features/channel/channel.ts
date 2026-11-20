/**
 * The sales channel a shopper arrived from: the ?ch= tag on a shared link (?ch=whatsapp), kept per store in local
 * storage with the cart, so it survives browsing until checkout. The latest tag seen wins, and it's cleared once an
 * order is placed. It's a hint for the owner (the browser reports it), never a business rule.
 */
const key = (store: string) => `silvano-channel-${store}`;

/** Tags the share buttons put on links, and the channel each one counts as in the API. */
export const CHANNEL_TAGS = { whatsapp: "WhatsApp", instagram: "Instagram", tiktok: "TikTok" } as const;

export function rememberChannel(store: string, tag: string) {
  const clean = tag.trim().toLowerCase().slice(0, 40);
  if (!clean) return;
  try {
    localStorage.setItem(key(store), clean);
  } catch {
    // Private browsing or storage switched off: the order just counts as Web.
  }
}

export function readChannel(store: string): string | null {
  try {
    return localStorage.getItem(key(store));
  } catch {
    return null;
  }
}

export function clearChannel(store: string) {
  try {
    localStorage.removeItem(key(store));
  } catch {
    // Nothing to clear.
  }
}

/** A store page's public address with a channel tag, for sharing. */
export function taggedUrl(origin: string, path: string, tag: string | null): string {
  const url = new URL(path, origin);
  if (tag) url.searchParams.set("ch", tag);
  return url.toString();
}
