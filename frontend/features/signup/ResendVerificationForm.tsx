"use client";

import { useActionState } from "react";
import { ResendState, resendVerificationAction } from "./actions";

/**
 * Sends the store confirmation email again. Right after signup the store address and email are already known, so
 * it's just a button; on its own page the owner types them in.
 */
export function ResendVerificationForm({ slug, email }: { slug?: string; email?: string }) {
  const [state, formAction, pending] = useActionState<ResendState, FormData>(resendVerificationAction, {});
  const known = Boolean(slug && email);

  return (
    <form action={formAction} className="flex flex-col gap-4 max-w-md">
      {known ? (
        <>
          <input type="hidden" name="slug" value={slug} />
          <input type="hidden" name="email" value={email} />
        </>
      ) : (
        <>
          <label className="flex flex-col gap-1 text-sm">
            Store address
            <div className="flex items-center border border-border rounded-lg overflow-hidden bg-surface">
              <span className="pl-3 text-ink-muted text-sm select-none">/s/</span>
              <input name="slug" required maxLength={63} className="flex-1 px-1 py-2 outline-none" />
            </div>
          </label>
          <label className="flex flex-col gap-1 text-sm">
            The email you signed up with
            <input name="email" type="email" required autoComplete="email" className="border border-border rounded-lg px-3 py-2" />
          </label>
        </>
      )}
      {state.error && (
        <p role="alert" className="text-sm text-red-600">
          {state.error}
        </p>
      )}
      {state.sentTo && !state.error && (
        <p role="status" className="text-sm text-success-text">
          {known
            ? `We sent a new link to ${state.sentTo}. Only the newest link works.`
            : `If that store is waiting to be confirmed and ${state.sentTo} is its owner's email, a new link is on its way. Only the newest link works.`}
        </p>
      )}
      <button
        type="submit"
        disabled={pending}
        className={
          known
            ? "self-start border border-border rounded-lg px-4 py-2 text-sm font-semibold disabled:opacity-50"
            : "bg-ink text-white rounded-lg px-4 py-2.5 font-semibold disabled:opacity-50"
        }
      >
        {pending ? "Sending…" : known ? "Resend email" : "Send a new link"}
      </button>
    </form>
  );
}
