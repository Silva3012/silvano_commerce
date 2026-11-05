"use client";

import { useActionState } from "react";
import { useStore } from "@/lib/use-store";
import { InviteFormState, inviteStaffAction } from "./team-actions";

export function InviteStaffForm() {
  const store = useStore();
  const [state, formAction, pending] = useActionState<InviteFormState, FormData>(inviteStaffAction.bind(null, store), {});

  return (
    <form action={formAction} className="flex flex-wrap items-end gap-3">
      <label className="flex flex-col gap-1 text-xs">
        Email
        <input name="email" type="email" required className="border rounded px-2 py-1 text-sm w-64" />
      </label>
      <button
        type="submit"
        disabled={pending}
        className="border rounded px-3 py-1.5 text-sm disabled:opacity-50 hover:border-gray-400"
      >
        {pending ? "Sending…" : "Send invite"}
      </button>
      {state.error && <p className="text-sm text-red-600 w-full">{state.error}</p>}
    </form>
  );
}
