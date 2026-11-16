/** The homepage sections a store can show. Keep in sync with `HomepageSections` in the API (Application/Settings). */
export type HomepageSection = "hero" | "categories" | "featured" | "videos" | "spotlight" | "shelves";

/** The text settings, saved with PUT /api/store-settings. */
export interface StoreSettingsText {
    storeName: string;
    heroEyebrow: string;
    heroHeadline: string;
    heroSubtext: string;
    searchPlaceholder: string;
    businessDescription: string;
}

export interface StoreSettings extends StoreSettingsText {
    /** Sections in display order; the API fills in the original homepage when a store hasn't chosen. */
    homepageSections: string[];
    spotlightProductId: string | null;
    /** The product whose photo the hero shows; null lets the hero choose. */
    heroProductId: string | null;
}
