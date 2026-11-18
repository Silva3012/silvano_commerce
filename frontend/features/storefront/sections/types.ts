import { Category } from "@/types/category";
import { Drop } from "@/types/drop";
import { Product } from "@/types/product";
import { StoreSettings } from "@/types/store-settings";
import { StoreVideo } from "@/types/video";

/** Everything the homepage loaded once, shared by whichever sections the store chose to show. */
export interface HomepageData {
  store: string;
  settings: StoreSettings;
  products: Product[];
  categories: Category[];
  videos: StoreVideo[];
  /** Only loaded when the store shows the drops section. */
  drops: Drop[];
  /** When the page was rendered (ms since epoch), so every section agrees on what's past. */
  now: number;
}

/** How many products "Featured products" shows; the hero picks its photo from beyond these. */
export const FEATURED_COUNT = 4;
