"use client";

import { useActionState } from "react";
import { AccountFormState } from "./actions";

/** New password + confirmation, for both resetting a password and accepting a staff invite. */
export function SetPasswordForm({
  action,
  submitLabel,
}: {
  action: (prev: AccountFormState, formData: FormData) => Promise<AccountFormState>;
  submitLabel: string;
}) {
  const [state, formAction, pending] = useActionState<AccountFormState, FormData>(action, {});

  return (
    <form action={formAction} className="flex flex-col gap-4 max-w-sm">
      <label className="flex flex-col gap-1 text-sm">
        New password
        <input
          name="password"
          type="password"
          required
          minLength={8}
          autoComplete="new-password"
          className="border border-border rounded-lg px-3 py-2"
        />
        <span className="text-xs text-ink-muted">At least 8 characters.</span>
      </label>
      <label className="flex flex-col gap-1 text-sm">
        Confirm password
        <input
          name="confirmPassword"
          type="password"
          required
          minLength={8}
          autoComplete="new-password"
          className="border border-border rounded-lg px-3 py-2"
        />
      </label>
      {state.error && (
        <p role="alert" className="text-sm text-red-600">
          {state.error}
        </p>
      )}
      <button type="submit" disabled={pending} className="bg-ink text-white rounded-lg px-4 py-2 font-semibold disabled:opacity-50">
        {pending ? "Saving…" : submitLabel}
      </button>
    </form>
  );
}
