import { apiFetch } from "@/lib/api-client";
import { AdminSession } from "@/types/auth";
import { MarketingAudience, MarketingAudienceCount, MarketingEmail } from "@/types/marketing";

function authHeaders(session: AdminSession) {
  return { Authorization: `Bearer ${session.token}` };
}

export interface MarketingEmailInput {
  audience: MarketingAudience;
  dropId: string | null;
  subject: string;
  body: string;
}

export function getMarketingEmails(session: AdminSession): Promise<MarketingEmail[]> {
  return apiFetch<MarketingEmail[]>(session.store, "/api/marketing-emails", { headers: authHeaders(session) });
}

export async function getMarketingEmail(session: AdminSession, id: string): Promise<MarketingEmail | null> {
  try {
    return await apiFetch<MarketingEmail>(session.store, `/api/marketing-emails/${encodeURIComponent(id)}`, {
      headers: authHeaders(session),
    });
  } catch (err) {
    if (err instanceof Error && err.message.startsWith("API error 404")) return null;
    throw err;
  }
}

export function getMarketingAudience(session: AdminSession, audience: MarketingAudience, dropId?: string): Promise<MarketingAudienceCount> {
  const query = new URLSearchParams({ audience });
  if (dropId) query.set("dropId", dropId);
  return apiFetch<MarketingAudienceCount>(session.store, `/api/marketing-emails/audience?${query}`, { headers: authHeaders(session) });
}

/** Sends one copy to the signed-in owner straight away. */
export function sendMarketingTest(session: AdminSession, input: MarketingEmailInput): Promise<void> {
  return apiFetch<void>(session.store, "/api/marketing-emails/test", {
    method: "POST",
    headers: authHeaders(session),
    body: JSON.stringify(input),
  });
}

/** Queues the email for everyone in the audience who agrees to marketing now. */
export function sendMarketingEmail(session: AdminSession, input: MarketingEmailInput): Promise<MarketingEmail> {
  return apiFetch<MarketingEmail>(session.store, "/api/marketing-emails", {
    method: "POST",
    headers: authHeaders(session),
    body: JSON.stringify(input),
  });
}
