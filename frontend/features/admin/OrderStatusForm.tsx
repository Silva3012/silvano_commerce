"use client";

import { useActionState } from "react";
import { FormState } from "./actions";

const STATUSES = ["Pending", "Confirmed", "Completed", "Cancelled"];

export function OrderStatusForm({
  action,
  currentStatus,
}: {
  action: (prevState: FormState, formData: FormData) => Promise<FormState>;
  currentStatus: string;
}) {
  const [state, formAction, pending] = useActionState<FormState, FormData>(action, {});

  return (
    <form action={formAction} className="flex items-end gap-3">
      <label className="flex flex-col gap-1 text-sm">
        Status
        <select name="status" defaultValue={currentStatus} className="border rounded px-3 py-2">
          {STATUSES.map((status) => (
            <option key={status} value={status}>
              {status}
            </option>
          ))}
        </select>
      </label>
      <button
        type="submit"
        disabled={pending}
        className="bg-black text-white rounded px-4 py-2 text-sm disabled:opacity-50"
      >
        {pending ? "Saving…" : "Update status"}
      </button>
      {state.error && <p className="text-sm text-red-600 w-full">{state.error}</p>}
    </form>
  );
}
