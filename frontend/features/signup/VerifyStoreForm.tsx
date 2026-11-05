"use client";

import { useActionState } from "react";
import { VerifyState, verifyStoreAction } from "./actions";

/**
 * A button rather than verifying on page load: email security scanners often open links before the
 * person does, which would otherwise use the one-time link up.
 */
export function VerifyStoreForm({ token }: { token: string }) {
  const [state, formAction, pending] = useActionState<VerifyState, FormData>(() => verifyStoreAction(token), {});

  return (
    <form action={formAction} className="flex flex-col gap-4 max-w-sm">
      {state.error && (
        <p role="alert" className="text-sm text-red-600">
          {state.error}
        </p>
      )}
      <button type="submit" disabled={pending} className="bg-ink text-white rounded-lg px-4 py-2.5 font-semibold disabled:opacity-50">
        {pending ? "Opening your store…" : "Confirm email and open my store"}
      </button>
    </form>
  );
}
