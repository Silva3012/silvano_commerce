import { HomepageSection } from "@/types/store-settings";

// Plain data about the homepage sections, kept apart from the section components so the admin layout form (a client
// component) doesn't pull the storefront sections into the browser bundle.

/** The admin's labels and descriptions for each section, in the order the layout form lists them. */
export const homepageSectionInfo: { key: HomepageSection; label: string; description: string }[] = [
  { key: "hero", label: "Hero", description: "Headline, search and a product photo." },
  { key: "drops", label: "Drops", description: "Your next events, launches or collections (manage them under Drops)." },
  { key: "videos", label: "Videos", description: "Your YouTube videos (manage them under Videos)." },
  { key: "spotlight", label: "Spotlight", description: "One product shown large, e.g. your next event's ticket." },
  { key: "shelves", label: "Shelves", description: "A row of products for each category, e.g. Tickets, then Merchandise." },
  { key: "categories", label: "Shop by category", description: "A tile for each category." },
  { key: "featured", label: "Featured products", description: "Your first four products." },
];

/** Starting points for the layout form; the owner can change either afterwards. */
export const homepagePresets: { name: string; sections: HomepageSection[] }[] = [
  { name: "Retail", sections: ["hero", "categories", "featured"] },
  { name: "Events & media", sections: ["hero", "drops", "videos", "spotlight", "shelves"] },
];

const sectionKeys = new Set<string>(homepageSectionInfo.map((s) => s.key));

export function isHomepageSection(key: string): key is HomepageSection {
  return sectionKeys.has(key);
}
