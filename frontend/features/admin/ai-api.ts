import { apiFetch } from "@/lib/api-client";
import { AdminAssistantResponse } from "@/types/admin-assistant";

function authHeaders(token: string) {
  return { Authorization: `Bearer ${token}` };
}

export function askAdminAssistant(token: string, question: string): Promise<AdminAssistantResponse> {
  return apiFetch<AdminAssistantResponse>("/api/ai/admin-assistant", {
    method: "POST",
    headers: authHeaders(token),
    body: JSON.stringify({ question }),
  });
}
