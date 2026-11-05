"use client";

import { useActionState } from "react";
import type { AccountFormState } from "./actions";

/** Asks for an email and sends a reset link; the same confirmation shows whether or not the address has an account. */
export function ForgotPasswordForm({
  action: requestReset,
}: {
  action: (prev: AccountFormState, formData: FormData) => Promise<AccountFormState>;
}) {
  const [state, action, pending] = useActionState<AccountFormState, FormData>(requestReset, {});

  if (state.done) {
    return (
      <p role="status" className="text-sm text-ink-muted max-w-sm">
        If that address has an account here, we&apos;ve emailed it a link to choose a new password. It expires in 1
        hour.
      </p>
    );
  }

  return (
    <form action={action} className="flex flex-col gap-4 max-w-sm">
      <label className="flex flex-col gap-1 text-sm">
        Email
        <input name="email" type="email" required autoComplete="username" className="border border-border rounded-lg px-3 py-2" />
      </label>
      {state.error && (
        <p role="alert" className="text-sm text-red-600">
          {state.error}
        </p>
      )}
      <button type="submit" disabled={pending} className="bg-ink text-white rounded-lg px-4 py-2 font-semibold disabled:opacity-50">
        {pending ? "Sending…" : "Email me a reset link"}
      </button>
    </form>
  );
}
