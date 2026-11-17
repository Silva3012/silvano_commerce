export interface CustomerProfile {
  name: string;
  email: string;
  /** Whether they've agreed to receive news and offers from this store. */
  marketingConsent: boolean;
}

/** One of the store's customers, as the admin list shows them. */
export interface CustomerSummary {
  id: string;
  name: string;
  email: string;
  hasAccount: boolean;
  orderCount: number;
  /** Orders not cancelled and not waiting for payment. */
  totalSpent: number;
  lastOrderAt: string | null;
  createdAt: string;
  marketingConsentAt: string | null;
  marketingConsentWithdrawnAt: string | null;
}
