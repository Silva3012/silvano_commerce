/** The homepage sections a store can show. Keep in sync with `HomepageSections` in the API (Application/Settings). */
export type HomepageSection = "hero" | "categories" | "featured" | "videos" | "spotlight" | "shelves" | "drops";

/** The text settings, saved with PUT /api/store-settings. */
export interface StoreSettingsText {
    storeName: string;
    heroEyebrow: string;
    heroHeadline: string;
    heroSubtext: string;
    searchPlaceholder: string;
    businessDescription: string;
}

/** How shoppers reach the store, shown in the footer. Saved with PUT /api/store-settings/contact; empty fields are null. */
export interface StoreContact {
    email: string | null;
    phone: string | null;
    /** Includes the country code, e.g. "+27 82 123 4567". */
    whatsApp: string | null;
    address: string | null;
    instagramUrl: string | null;
    facebookUrl: string | null;
    tikTokUrl: string | null;
    youTubeUrl: string | null;
}

export interface StoreSettings extends StoreSettingsText {
    /** Sections in display order; the API fills in the original homepage when a store hasn't chosen. */
    homepageSections: string[];
    spotlightProductId: string | null;
    /** The product whose photo the hero shows; null lets the hero choose. */
    heroProductId: string | null;
    contact: StoreContact;
    /** What the storefront calls drops; "Drops" unless the owner renamed them. */
    dropsLabel: string;
    fulfilment: StoreFulfilment;
}

/** Which ways shoppers can get orders (at least one) and what checkout says about each. PUT /api/store-settings/fulfilment. */
export interface StoreFulfilment {
    offersCollection: boolean;
    offersDelivery: boolean;
    collectionDetails: string | null;
    deliveryDetails: string | null;
}
