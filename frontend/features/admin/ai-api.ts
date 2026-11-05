import { apiFetch } from "@/lib/api-client";
import { AdminSession } from "@/types/auth";
import { AdminAssistantResponse } from "@/types/admin-assistant";

function authHeaders(session: AdminSession) {
  return { Authorization: `Bearer ${session.token}` };
}

export function askAdminAssistant(session: AdminSession, question: string): Promise<AdminAssistantResponse> {
  return apiFetch<AdminAssistantResponse>(session.store, "/api/ai/admin-assistant", {
    method: "POST",
    headers: authHeaders(session),
    body: JSON.stringify({ question }),
  });
}
