"use client";

import { useActionState } from "react";
import { toDateTimeLocal } from "@/lib/drop-time";
import { useStore } from "@/lib/use-store";
import { Drop } from "@/types/drop";
import { DropFormState, createDropAction, updateDropAction } from "./drops-actions";

const input = "border border-border rounded px-2 py-1.5 text-sm bg-surface";

/** Creates a drop, or edits one when `drop` is given. A refused save keeps what was typed. */
export function DropForm({ drop }: { drop?: Drop }) {
  const store = useStore();
  const action = drop ? updateDropAction.bind(null, store, drop.id) : createDropAction.bind(null, store);
  const [state, formAction, pending] = useActionState<DropFormState, FormData>(action, {});
  const values = state.values ?? {
    name: drop?.name ?? "",
    description: drop?.description ?? "",
    startsAt: toDateTimeLocal(drop?.startsAt ?? null),
    location: drop?.location ?? "",
  };

  return (
    <form key={state.attempt ?? 0} action={formAction} className="grid gap-3 max-w-xl">
      <label className="flex flex-col gap-1 text-sm">
        Name
        <input name="name" type="text" required maxLength={200} defaultValue={values.name} className={input} />
      </label>
      <div className="flex flex-wrap gap-3">
        <label className="flex flex-col gap-1 text-sm">
          Date and time <span className="text-xs text-ink-muted">Optional. South African time.</span>
          <input name="startsAt" type="datetime-local" defaultValue={values.startsAt} className={input} />
        </label>
        <label className="flex flex-col gap-1 text-sm flex-1 min-w-[200px]">
          Place <span className="text-xs text-ink-muted">Optional, e.g. a venue and city.</span>
          <input name="location" type="text" maxLength={200} defaultValue={values.location} className={input} />
        </label>
      </div>
      <label className="flex flex-col gap-1 text-sm">
        Description <span className="text-xs text-ink-muted">Optional. Shown on the drop&apos;s page.</span>
        <textarea name="description" rows={3} maxLength={2000} defaultValue={values.description} className={input} />
      </label>
      <div className="flex items-center gap-3">
        <button
          type="submit"
          disabled={pending}
          className="bg-ink text-white rounded-lg px-4 py-2 text-sm font-semibold disabled:opacity-50"
        >
          {pending ? "Saving…" : drop ? "Save details" : "Create drop"}
        </button>
        {state.error && (
          <p role="alert" className="text-sm text-red-600">
            {state.error}
          </p>
        )}
      </div>
    </form>
  );
}
