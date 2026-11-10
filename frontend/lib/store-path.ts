/** Every storefront and admin page lives under its store's slug: /s/{store}/... */
export function storePath(store: string, path: string = "/"): string {
  return path === "/" ? `/s/${store}` : `/s/${store}${path}`;
}

/** The store the platform landing page links to as "See a demo store" (hidden if it doesn't exist). */
export const DEMO_STORE = process.env.DEMO_STORE_SLUG ?? "marula-lane";
