import { apiFetch, apiFetchText } from "@/lib/api-client";
import { AdminSession } from "@/types/auth";
import { Drop, DropBuyer, DropDetail } from "@/types/drop";

function authHeaders(session: AdminSession) {
  return { Authorization: `Bearer ${session.token}` };
}

export interface DropInput {
  name: string;
  description: string | null;
  /** UTC ISO time, or null. */
  startsAt: string | null;
  location: string | null;
}

export function getAdminDrops(session: AdminSession): Promise<Drop[]> {
  // includeInactive: every drop, even empty ones; without it the API lists only drops with something on sale.
  return apiFetch<Drop[]>(session.store, "/api/drops?includeInactive=true", { headers: authHeaders(session) });
}

/** The drop with all its products, hidden ones included; null if it isn't this store's. */
export async function getAdminDrop(session: AdminSession, id: string): Promise<DropDetail | null> {
  try {
    return await apiFetch<DropDetail>(session.store, `/api/drops/${encodeURIComponent(id)}?includeInactive=true`, {
      headers: authHeaders(session),
    });
  } catch (err) {
    if (err instanceof Error && err.message.startsWith("API error 404")) return null;
    throw err;
  }
}

export function createDrop(session: AdminSession, input: DropInput): Promise<Drop> {
  return apiFetch<Drop>(session.store, "/api/drops", {
    method: "POST",
    headers: authHeaders(session),
    body: JSON.stringify(input),
  });
}

export function updateDrop(session: AdminSession, id: string, input: DropInput): Promise<Drop> {
  return apiFetch<Drop>(session.store, `/api/drops/${encodeURIComponent(id)}`, {
    method: "PUT",
    headers: authHeaders(session),
    body: JSON.stringify(input),
  });
}

export function setDropProducts(session: AdminSession, id: string, productIds: string[]): Promise<void> {
  return apiFetch<void>(session.store, `/api/drops/${encodeURIComponent(id)}/products`, {
    method: "PUT",
    headers: authHeaders(session),
    body: JSON.stringify({ productIds }),
  });
}

export function deleteDrop(session: AdminSession, id: string): Promise<void> {
  return apiFetch<void>(session.store, `/api/drops/${encodeURIComponent(id)}`, {
    method: "DELETE",
    headers: authHeaders(session),
  });
}

export function getDropBuyers(session: AdminSession, id: string): Promise<DropBuyer[]> {
  return apiFetch<DropBuyer[]>(session.store, `/api/drops/${encodeURIComponent(id)}/buyers`, {
    headers: authHeaders(session),
  });
}

/** The CSV of the drop's buyers who agreed to marketing. Owner only. */
export function getDropMarketingListCsv(session: AdminSession, id: string): Promise<string> {
  return apiFetchText(session.store, `/api/drops/${encodeURIComponent(id)}/buyers/marketing-list`, {
    headers: authHeaders(session),
  });
}
