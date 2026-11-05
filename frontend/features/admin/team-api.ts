import { apiFetch } from "@/lib/api-client";
import { AdminSession } from "@/types/auth";
import { TeamMember } from "@/types/team";

function authHeaders(session: AdminSession) {
  return { Authorization: `Bearer ${session.token}` };
}

export function getTeam(session: AdminSession): Promise<TeamMember[]> {
  return apiFetch<TeamMember[]>(session.store, "/api/team", { headers: authHeaders(session) });
}

export function inviteStaff(session: AdminSession, email: string): Promise<TeamMember> {
  return apiFetch<TeamMember>(session.store, "/api/team/invites", {
    method: "POST",
    headers: authHeaders(session),
    body: JSON.stringify({ email }),
  });
}

export function removeTeamMember(session: AdminSession, userId: string): Promise<void> {
  return apiFetch<void>(session.store, `/api/team/${userId}`, {
    method: "DELETE",
    headers: authHeaders(session),
  });
}
