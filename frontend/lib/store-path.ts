/** Every storefront and admin page lives under its store's slug: /s/{store}/... */
export function storePath(store: string, path: string = "/"): string {
  return path === "/" ? `/s/${store}` : `/s/${store}${path}`;
}

/** The store new visitors land on until the platform has its own landing page. */
export const DEFAULT_STORE = process.env.DEFAULT_STORE_SLUG ?? "silvano";
