"use client";

import { useActionState } from "react";
import { useStore } from "@/lib/use-store";
import { RegisterState, registerAction } from "./actions";

export function RegisterForm() {
  const store = useStore();
  const [state, formAction, pending] = useActionState<RegisterState, FormData>(registerAction.bind(null, store), {});

  if (state.sentTo) {
    return (
      <div role="status" className="max-w-sm flex flex-col gap-2">
        <h2 className="font-display text-xl font-medium">Check your email</h2>
        <p className="text-sm text-ink-muted">
          We sent a link to <strong className="text-ink">{state.sentTo}</strong>. Open it to choose your password and
          finish creating your account. The link expires in 24 hours.
        </p>
      </div>
    );
  }

  return (
    <form action={formAction} className="flex flex-col gap-4 max-w-sm">
      <label className="flex flex-col gap-1 text-sm">
        Name
        <input name="name" required maxLength={200} autoComplete="name" className="border border-border rounded-lg px-3 py-2" />
      </label>
      <label className="flex flex-col gap-1 text-sm">
        Email
        <input name="email" type="email" required autoComplete="email" className="border border-border rounded-lg px-3 py-2" />
        <span className="text-xs text-ink-muted">Use the email you&apos;ve ordered with to see those orders too.</span>
      </label>
      {state.error && (
        <p role="alert" className="text-sm text-red-600">
          {state.error}
        </p>
      )}
      <button type="submit" disabled={pending} className="bg-ink text-white rounded-lg px-4 py-2 font-semibold disabled:opacity-50">
        {pending ? "Sending…" : "Create account"}
      </button>
    </form>
  );
}
