import { Category } from "@/types/category";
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
}

/** How many products "Featured products" shows; the hero picks its photo from beyond these. */
export const FEATURED_COUNT = 4;
