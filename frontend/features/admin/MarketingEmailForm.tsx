"use client";

import { useActionState, useState } from "react";
import { useStore } from "@/lib/use-store";
import { MarketingFormState, MarketingFormValues, marketingEmailAction } from "./marketing-actions";

const input = "border border-border rounded px-2 py-1.5 text-sm bg-surface";

export interface AudienceOption {
  /** "all", or a drop's id. */
  value: string;
  label: string;
  /** How many people it reaches now. */
  count: number;
}

function people(count: number) {
  return `${count} ${count === 1 ? "person" : "people"}`;
}

/**
 * Writes a marketing email: who to (all subscribers, or a drop's buyers), a subject and a plain-text message. "Send a
 * test to me" emails the owner a copy; "Send to N people" asks first, then queues it. What was typed survives either
 * reply, since the form is remounted with the values the action returns.
 */
export function MarketingEmailForm({
  audiences,
  initialAudience,
  remainingToday,
}: {
  audiences: AudienceOption[];
  initialAudience: string;
  remainingToday: number;
}) {
  const store = useStore();
  const [state, formAction, pending] = useActionState<MarketingFormState, FormData>(marketingEmailAction.bind(null, store), {});
  const values = state.values ?? { audience: initialAudience, subject: "", body: "" };

  return (
    <form key={state.attempt ?? 0} action={formAction} className="grid gap-4 max-w-2xl">
      <Fields values={values} audiences={audiences} remainingToday={remainingToday} pending={pending} />
      {state.error && (
        <p role="alert" className="text-sm text-red-600">
          {state.error}
        </p>
      )}
      {state.notice && (
        <p role="status" className="text-sm text-success-text">
          {state.notice}
        </p>
      )}
    </form>
  );
}

function Fields({
  values,
  audiences,
  remainingToday,
  pending,
}: {
  values: MarketingFormValues;
  audiences: AudienceOption[];
  remainingToday: number;
  pending: boolean;
}) {
  const [audience, setAudience] = useState(audiences.some((a) => a.value === values.audience) ? values.audience : "all");
  const count = audiences.find((a) => a.value === audience)?.count ?? 0;

  return (
    <>
      <label className="flex flex-col gap-1 text-sm">
        Send to
        <select name="audience" value={audience} onChange={(event) => setAudience(event.target.value)} className={input}>
          {audiences.map((option) => (
            <option key={option.value} value={option.value}>
              {option.label} ({people(option.count)})
            </option>
          ))}
        </select>
        <span className="text-xs text-ink-muted">
          Only customers who ticked &quot;Send me news and offers&quot; get it. You can still email {people(remainingToday)}{" "}
          today.
        </span>
      </label>
      <label className="flex flex-col gap-1 text-sm">
        Subject
        <input name="subject" type="text" required maxLength={150} defaultValue={values.subject} className={input} />
      </label>
      <label className="flex flex-col gap-1 text-sm">
        Message
        <span className="text-xs text-ink-muted">
          Plain text. Leave a blank line between paragraphs; web addresses become links. Emails about a drop get a button to
          its page, and every email ends with who it&apos;s from and an unsubscribe link.
        </span>
        <textarea name="body" required rows={10} maxLength={5000} defaultValue={values.body} className={input} />
      </label>
      <div className="flex flex-wrap items-center gap-3">
        <button
          type="submit"
          name="intent"
          value="test"
          disabled={pending}
          className="border border-border rounded-lg px-4 py-2 text-sm font-medium disabled:opacity-50"
        >
          Send a test to me
        </button>
        <button
          type="submit"
          name="intent"
          value="send"
          disabled={pending || count === 0}
          onClick={(event) => {
            if (!window.confirm(`Send this email to ${people(count)}? This can't be undone.`)) event.preventDefault();
          }}
          className="bg-ink text-white rounded-lg px-4 py-2 text-sm font-semibold disabled:opacity-50"
        >
          {pending ? "Working…" : `Send to ${people(count)}`}
        </button>
      </div>
      <p className="text-xs text-ink-muted">
        Emails go out gradually, a few every minute, so a big list can take a while. You can follow progress on the next
        page.
      </p>
    </>
  );
}
