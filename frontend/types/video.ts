/** A storefront video. `videoId` is the YouTube id the API has already validated; embeds are built from it alone. */
export interface StoreVideo {
  id: string;
  title: string;
  videoId: string;
  url: string;
  displayOrder: number;
  isActive: boolean;
}
