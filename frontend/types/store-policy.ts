/** The policy pages a store can publish. Keep in sync with `StorePolicyKinds` in the API (Application/StorePolicies). */
export type StorePolicyKind = "privacy" | "returns" | "terms";

export const STORE_POLICY_KINDS: StorePolicyKind[] = ["privacy", "returns", "terms"];

export const STORE_POLICY_TITLES: Record<StorePolicyKind, string> = {
  privacy: "Privacy policy",
  returns: "Returns and refunds",
  terms: "Terms and conditions",
};

export function isStorePolicyKind(value: string): value is StorePolicyKind {
  return (STORE_POLICY_KINDS as string[]).includes(value);
}

export interface StorePolicySummary {
  kind: StorePolicyKind;
  title: string;
  updatedAt: string;
}

export interface StorePolicy extends StorePolicySummary {
  /** Plain text: "## " starts a heading, "- " a bullet, a blank line a new paragraph. Never HTML. */
  body: string;
}
