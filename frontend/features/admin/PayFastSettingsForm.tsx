"use client";

import { useActionState } from "react";
import { useStore } from "@/lib/use-store";
import { PayFastFormState, savePayFastAction } from "./payments-actions";

/** Connect the store's own PayFast sandbox account. The key and passphrase are never shown again once saved. */
export function PayFastSettingsForm({ merchantId }: { merchantId: string | null }) {
  const store = useStore();
  const [state, formAction, pending] = useActionState<PayFastFormState, FormData>(savePayFastAction.bind(null, store), {});

  return (
    <form action={formAction} className="flex flex-col gap-4 max-w-md">
      <label className="flex flex-col gap-1 text-sm">
        Merchant ID
        <input
          id="merchantId"
          name="merchantId"
          required
          inputMode="numeric"
          pattern="[0-9]+"
          defaultValue={merchantId ?? ""}
          className="border border-border rounded-lg px-3 py-2"
        />
      </label>
      <label className="flex flex-col gap-1 text-sm">
        Merchant key
        <input id="merchantKey" name="merchantKey" required autoComplete="off" className="border border-border rounded-lg px-3 py-2" />
      </label>
      <label className="flex flex-col gap-1 text-sm">
        Passphrase
        <input
          id="passphrase"
          name="passphrase"
          type="password"
          autoComplete="off"
          className="border border-border rounded-lg px-3 py-2"
        />
        <span className="text-xs text-ink-muted">
          Only if you set one in your PayFast sandbox account (Settings → Developer settings). It must match exactly.
        </span>
      </label>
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
        {pending ? "Saving…" : "Save PayFast account"}
      </button>
    </form>
  );
}
