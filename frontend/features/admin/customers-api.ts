import { apiFetch, apiFetchText } from "@/lib/api-client";
import { AdminSession } from "@/types/auth";
import { CustomerSummary } from "@/types/customer";
import { Order } from "@/types/order";

export interface CustomerDetail {
  customer: CustomerSummary;
  orders: Order[];
}

export function getAdminCustomers(
  session: AdminSession,
  filter: { search?: string; marketingConsentOnly?: boolean } = {},
): Promise<CustomerSummary[]> {
  const query = new URLSearchParams();
  if (filter.search) query.set("search", filter.search);
  if (filter.marketingConsentOnly) query.set("marketingConsentOnly", "true");
  const qs = query.toString();
  return apiFetch<CustomerSummary[]>(session.store, `/api/customers${qs ? `?${qs}` : ""}`, {
    headers: { Authorization: `Bearer ${session.token}` },
  });
}

/** The customer and their orders, or null if they aren't this store's. */
export async function getAdminCustomer(session: AdminSession, id: string): Promise<CustomerDetail | null> {
  try {
    return await apiFetch<CustomerDetail>(session.store, `/api/customers/${encodeURIComponent(id)}`, {
      headers: { Authorization: `Bearer ${session.token}` },
    });
  } catch (err) {
    if (err instanceof Error && err.message.startsWith("API error 404")) return null;
    throw err;
  }
}

/** The CSV of customers who agreed to marketing. Owner only. */
export function getMarketingListCsv(session: AdminSession): Promise<string> {
  return apiFetchText(session.store, "/api/customers/marketing-list", {
    headers: { Authorization: `Bearer ${session.token}` },
  });
}
