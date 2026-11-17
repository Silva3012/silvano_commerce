import { apiFetch } from "@/lib/api-client";
import { AdminSession } from "@/types/auth";
import { StorePolicy, StorePolicyKind } from "@/types/store-policy";

/** Publishes the policy, or replaces its text. Owner only. */
export function saveStorePolicy(session: AdminSession, kind: StorePolicyKind, body: string): Promise<StorePolicy> {
  return apiFetch<StorePolicy>(session.store, `/api/store-policies/${kind}`, {
    method: "PUT",
    headers: { Authorization: `Bearer ${session.token}` },
    body: JSON.stringify({ body }),
  });
}

/** Unpublishes the policy. Owner only. */
export function deleteStorePolicy(session: AdminSession, kind: StorePolicyKind): Promise<void> {
  return apiFetch<void>(session.store, `/api/store-policies/${kind}`, {
    method: "DELETE",
    headers: { Authorization: `Bearer ${session.token}` },
  });
}

/** A template filled in with the store's name and contact details. Not published until saved. */
export function getStorePolicyTemplate(session: AdminSession, kind: StorePolicyKind): Promise<{ body: string }> {
  return apiFetch<{ body: string }>(session.store, `/api/store-policies/${kind}/template`, {
    headers: { Authorization: `Bearer ${session.token}` },
  });
}
