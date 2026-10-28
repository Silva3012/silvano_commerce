"use client";

import { useActionState } from "react";
import { AdminAssistantFormState } from "./actions";

export function AdminAssistantForm({
  action,
}: {
  action: (prevState: AdminAssistantFormState, formData: FormData) => Promise<AdminAssistantFormState>;
}) {
  const [state, formAction, pending] = useActionState<AdminAssistantFormState, FormData>(action, {});

  return (
    <div className="max-w-2xl">
      <form action={formAction} className="flex flex-col gap-3">
        <label className="flex flex-col gap-1 text-sm">
          Ask a question about products, inventory, or orders
          <textarea
            name="question"
            rows={2}
            placeholder="Which products are low in stock?"
            className="border rounded px-3 py-2"
          />
        </label>
        <button
          type="submit"
          disabled={pending}
          className="self-start bg-black text-white rounded px-4 py-2 text-sm disabled:opacity-50"
        >
          {pending ? "Thinking…" : "Ask"}
        </button>
      </form>

      {state.error && <p className="text-sm text-red-600 mt-4">{state.error}</p>}

      {state.answer && (
        <div className="mt-6 border rounded-lg p-4">
          <p className="whitespace-pre-wrap">{state.answer}</p>
          {state.toolCalls && state.toolCalls.length > 0 && (
            <p className="text-xs text-gray-500 mt-3">
              Used: {state.toolCalls.join(", ")}
            </p>
          )}
        </div>
      )}
    </div>
  );
}
