"use server";

import { redirect } from "next/navigation";
import { requireOwner } from "@/features/auth/session";
import { apiErrorMessage } from "@/lib/api-error";
import { storePath } from "@/lib/store-path";
import { inviteStaff, removeTeamMember } from "./team-api";

export interface InviteFormState {
  error?: string;
}

export async function inviteStaffAction(store: string, _prev: InviteFormState, formData: FormData): Promise<InviteFormState> {
  const session = await requireOwner(store);
  const email = String(formData.get("email") ?? "").trim();
  if (!email) return { error: "Enter an email address." };
  try {
    await inviteStaff(session, email);
  } catch (err) {
    if (err instanceof Error && err.message.startsWith("API error 503")) {
      return { error: "The invite was saved, but we couldn't send the email. Use Resend to try again." };
    }
    return { error: apiErrorMessage(err) };
  }
  redirect(storePath(store, `/admin/team?invited=${encodeURIComponent(email)}`));
}

/** Re-sending an invite issues a fresh link and cancels the old one. */
export async function resendInviteAction(store: string, formData: FormData): Promise<void> {
  const session = await requireOwner(store);
  const email = String(formData.get("email") ?? "");
  let failed = false;
  try {
    await inviteStaff(session, email);
  } catch {
    failed = true;
  }
  redirect(storePath(store, failed ? "/admin/team?resendFailed=1" : `/admin/team?invited=${encodeURIComponent(email)}`));
}

export async function removeTeamMemberAction(store: string, formData: FormData): Promise<void> {
  const session = await requireOwner(store);
  await removeTeamMember(session, String(formData.get("id") ?? ""));
  redirect(storePath(store, "/admin/team"));
}
