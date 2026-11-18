"use server";

import { redirect } from "next/navigation";
import { requireOwner } from "@/features/auth/session";
import { apiErrorMessage } from "@/lib/api-error";
import { storePath } from "@/lib/store-path";
import { MarketingAudience } from "@/types/marketing";
import { MarketingEmailInput, sendMarketingEmail, sendMarketingTest } from "./marketing-api";

/** What the form had in it, so it can be shown again (React resets a form after its action). */
export interface MarketingFormValues {
  /** "all", or the id of a drop whose buyers to email. */
  audience: string;
  subject: string;
  body: string;
}

export interface MarketingFormState {
  error?: string;
  /** Set after a test copy was sent. */
  notice?: string;
  values?: MarketingFormValues;
  /** Changes on every reply, so the form remounts with `values`. */
  attempt?: number;
}

function readValues(formData: FormData): MarketingFormValues {
  return {
    audience: String(formData.get("audience") ?? "all"),
    subject: String(formData.get("subject") ?? ""),
    body: String(formData.get("body") ?? ""),
  };
}

function toInput(values: MarketingFormValues): MarketingEmailInput {
  const toAll = values.audience === "all";
  return {
    audience: (toAll ? "AllSubscribers" : "DropBuyers") satisfies MarketingAudience,
    dropId: toAll ? null : values.audience,
    subject: values.subject,
    body: values.body,
  };
}

/**
 * The compose form's one action: its two buttons send `intent` "test" (a copy to the owner, then back to the form) or
 * "send" (to everyone in the audience, then to the email's progress page).
 */
export async function marketingEmailAction(store: string, prev: MarketingFormState, formData: FormData): Promise<MarketingFormState> {
  const session = await requireOwner(store);
  const values = readValues(formData);
  const attempt = (prev.attempt ?? 0) + 1;

  if (formData.get("intent") === "test") {
    try {
      await sendMarketingTest(session, toInput(values));
    } catch (err) {
      return { error: apiErrorMessage(err), values, attempt };
    }
    return { notice: `Test sent to ${session.email}. Check your inbox.`, values, attempt };
  }

  let id: string;
  try {
    id = (await sendMarketingEmail(session, toInput(values))).id;
  } catch (err) {
    return { error: apiErrorMessage(err), values, attempt };
  }
  redirect(storePath(store, `/admin/marketing/${id}?sent=1`));
}
