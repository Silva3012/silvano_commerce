/** Who a marketing email goes to. Either way, only customers who agreed to news and offers. */
export type MarketingAudience = "AllSubscribers" | "DropBuyers";

/** A sent marketing email and how far sending has got. `waiting` includes any being sent right now. */
export interface MarketingEmail {
  id: string;
  subject: string;
  body: string;
  audience: MarketingAudience;
  dropId: string | null;
  dropName: string | null;
  createdAt: string;
  total: number;
  sent: number;
  waiting: number;
  skipped: number;
  failed: number;
}

/** How many people an audience reaches now, and how many more the store can email in the next 24 hours. */
export interface MarketingAudienceCount {
  count: number;
  remainingToday: number;
}

/** What the unsubscribe page shows. */
export interface UnsubscribeInfo {
  storeName: string;
  maskedEmail: string;
  subscribed: boolean;
}
