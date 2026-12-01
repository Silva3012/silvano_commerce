"use client";

import { useActionState } from "react";
import { useStore } from "@/lib/use-store";
import { CredentialField } from "@/types/payments";
import { connectGatewayAction, GatewayFormState } from "./payments-actions";

/**
 * Connect one gateway with the store's own account. The fields come from the API (each gateway says what it needs),
 * so a new gateway needs no new form. Secret values are never shown again once saved.
 */
export function GatewayConnectForm({
  provider,
  displayName,
  fields,
  initial,
}: {
  provider: string;
  displayName: string;
  fields: CredentialField[];
  /** Saved non-secret values (e.g. the merchant ID), to prefill. */
  initial: Record<string, string>;
}) {
  const store = useStore();
  const [state, formAction, pending] = useActionState<GatewayFormState, FormData>(
    connectGatewayAction.bind(null, store, provider),
    {}
  );
  const values = state.values ?? initial;
  const id = (name: string) => `${provider.toLowerCase()}-${name}`;

  return (
    <form key={state.attempt ?? 0} action={formAction} className="flex flex-col gap-4 max-w-md">
      {fields.map((field) => (
        <div key={field.name} className="flex flex-col gap-1 text-sm">
          {/* The help text is outside the label, so the field's accessible name is just its label. */}
          <label htmlFor={id(field.name)}>
            {field.label}
            {!field.required && <span className="text-ink-muted"> (optional)</span>}
          </label>
          {field.secret && <input type="hidden" name="$secret" value={field.name} />}
          <input
            id={id(field.name)}
            name={field.name}
            required={field.required}
            type={field.secret ? "password" : "text"}
            autoComplete="off"
            spellCheck={false}
            aria-describedby={field.help ? id(`${field.name}-help`) : undefined}
            defaultValue={field.secret ? "" : (values[field.name] ?? "")}
            className="border border-border rounded-lg px-3 py-2"
          />
          {field.help && (
            <p id={id(`${field.name}-help`)} className="text-xs text-ink-muted">
              {field.help}
            </p>
          )}
        </div>
      ))}
      {state.error && (
        <p role="alert" className="text-sm text-red-600">
          {state.error}
        </p>
      )}
      <button
        type="submit"
        disabled={pending}
        className="bg-ink text-white rounded-lg px-4 py-2 font-semibold disabled:opacity-50 w-fit"
      >
        {pending ? "Connecting…" : `Save ${displayName} account`}
      </button>
    </form>
  );
}
