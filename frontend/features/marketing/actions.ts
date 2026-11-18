"use server";

import { redirect } from "next/navigation";
import { apiFetch } from "@/lib/api-client";
import { storePath } from "@/lib/store-path";

/** The confirm button on the unsubscribe page. Comes back to the same page, which then says it's done. */
export async function unsubscribeAction(store: string, token: string): Promise<void> {
  await apiFetch<void>(store, "/api/unsubscribe", { method: "POST", body: JSON.stringify({ token }) });
  redirect(storePath(store, `/unsubscribe?token=${encodeURIComponent(token)}`));
}
