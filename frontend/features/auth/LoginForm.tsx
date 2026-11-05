"use client";

import { useActionState } from "react";
import type { LoginState } from "./actions";

/** Email + password sign-in, for store staff (/admin/login) and shoppers (/account/login). */
export function LoginForm({ action: signIn }: { action: (prev: LoginState, formData: FormData) => Promise<LoginState> }) {
  const [state, action, pending] = useActionState<LoginState, FormData>(signIn, {});

  return (
    <form action={action} className="flex flex-col gap-4 max-w-sm">
      <label className="flex flex-col gap-1 text-sm">
        Email
        <input
          name="email"
          type="email"
          required
          autoComplete="username"
          className="border border-border rounded-lg px-3 py-2"
        />
      </label>
      <label className="flex flex-col gap-1 text-sm">
        Password
        <input
          name="password"
          type="password"
          required
          autoComplete="current-password"
          className="border border-border rounded-lg px-3 py-2"
        />
      </label>
      {state.error && (
        <p role="alert" className="text-sm text-red-600">
          {state.error}
        </p>
      )}
      <button
        type="submit"
        disabled={pending}
        className="bg-ink text-white rounded-lg px-4 py-2 font-semibold disabled:opacity-50"
      >
        {pending ? "Signing in…" : "Sign in"}
      </button>
    </form>
  );
}
