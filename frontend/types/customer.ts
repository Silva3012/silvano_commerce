export interface CustomerProfile {
  name: string;
  email: string;
  /** Whether they've agreed to receive news and offers from this store. */
  marketingConsent: boolean;
  /** Their latest phone number (+27…), to fill in at checkout. */
  phone: string | null;
}

/** One of the store's customers, as the admin list shows them. */
export interface CustomerSummary {
  id: string;
  name: string;
  email: string;
  /** Latest phone number given with an order (+27…). */
  phone: string | null;
  hasAccount: boolean;
  orderCount: number;
  /** Orders not cancelled and not waiting for payment. */
  totalSpent: number;
  lastOrderAt: string | null;
  createdAt: string;
  marketingConsentAt: string | null;
  marketingConsentWithdrawnAt: string | null;
}
