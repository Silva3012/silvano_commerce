import { apiFetch } from "@/lib/api-client";
import { AdminSession } from "@/types/auth";
import { StoreContact, StoreFulfilment, StoreSettings, StoreSettingsText } from "@/types/store-settings";

export function updateStoreSettings(session: AdminSession, input: StoreSettingsText): Promise<StoreSettings> {
  return apiFetch<StoreSettings>(session.store, "/api/store-settings", {
    method: "PUT",
    headers: { Authorization: `Bearer ${session.token}` },
    body: JSON.stringify(input),
  });
}

/** Replaces the footer contact details and social links; the other settings are untouched. */
export function updateStoreContact(session: AdminSession, input: StoreContact): Promise<StoreSettings> {
  return apiFetch<StoreSettings>(session.store, "/api/store-settings/contact", {
    method: "PUT",
    headers: { Authorization: `Bearer ${session.token}` },
    body: JSON.stringify(input),
  });
}

export interface HomepageInput {
  homepageSections: string[];
  spotlightProductId: string | null;
  heroProductId: string | null;
  /** Blank means "Drops". */
  dropsLabel: string;
}

/** Saves only the homepage layout; the text settings are untouched. */
export function updateHomepage(session: AdminSession, input: HomepageInput): Promise<StoreSettings> {
  return apiFetch<StoreSettings>(session.store, "/api/store-settings/homepage", {
    method: "PUT",
    headers: { Authorization: `Bearer ${session.token}` },
    body: JSON.stringify(input),
  });
}

export function updateStoreFulfilment(session: AdminSession, input: StoreFulfilment): Promise<StoreSettings> {
  return apiFetch<StoreSettings>(session.store, "/api/store-settings/fulfilment", {
    method: "PUT",
    headers: { Authorization: `Bearer ${session.token}` },
    body: JSON.stringify(input),
  });
}
