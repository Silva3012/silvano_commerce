import { ComponentType } from "react";
import { HomepageSection } from "@/types/store-settings";
import { CategoriesSection } from "./sections/CategoriesSection";
import { DropsSection } from "./sections/DropsSection";
import { FeaturedSection } from "./sections/FeaturedSection";
import { HeroSection } from "./sections/HeroSection";
import { ShelvesSection } from "./sections/ShelvesSection";
import { SpotlightSection } from "./sections/SpotlightSection";
import { VideosSection } from "./sections/VideosSection";
import { HomepageData } from "./sections/types";

export { isHomepageSection } from "./section-info";

/**
 * The homepage section registry. A store's homepage is the list of section keys it chose, rendered in order, so a
 * boutique and a DJ selling tickets differ only by configuration (ADR-017). Keys match `HomepageSections` in the API.
 */
export const homepageSections: Record<HomepageSection, ComponentType<HomepageData>> = {
  hero: HeroSection,
  categories: CategoriesSection,
  featured: FeaturedSection,
  videos: VideosSection,
  spotlight: SpotlightSection,
  shelves: ShelvesSection,
  drops: DropsSection,
};

