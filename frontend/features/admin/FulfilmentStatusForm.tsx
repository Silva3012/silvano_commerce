"use client";

import { useActionState, useState } from "react";
import { useStore } from "@/lib/use-store";
import { FulfilmentMethod, FulfilmentStatus } from "@/types/order";
import { FulfilmentStatusFormState, updateFulfilmentStatusAction } from "./fulfilment-status-actions";

const input = "border border-border rounded px-3 py-2 text-sm bg-surface";

/** The steps that fit how the order arrives (the API checks the same rule). */
export function stepsFor(method: FulfilmentMethod | null | undefined): { value: FulfilmentStatus; label: string }[] {
  if (method === "Collection") {
    return [
      { value: "Unfulfilled", label: "Being prepared" },
      { value: "ReadyForCollection", label: "Ready for collection" },
      { value: "Delivered", label: "Collected" },
    ];
  }
  if (method === "Delivery") {
    return [
      { value: "Unfulfilled", label: "Being prepared" },
      { value: "Shipped", label: "Shipped" },
      { value: "Delivered", label: "Delivered" },
    ];
  }
  return [
    { value: "Unfulfilled", label: "Being prepared" },
    { value: "ReadyForCollection", label: "Ready for collection" },
    { value: "Shipped", label: "Shipped" },
    { value: "Delivered", label: "Delivered" },
  ];
}

/**
 * Moves an order on: the steps for its collection or delivery, and a tracking number and link when it's shipped. The
 * shopper is emailed when it becomes ready for collection or shipped. Remounted with what was typed after a refused save.
 */
export function FulfilmentStatusForm({
  orderId,
  method,
  current,
  trackingNumber,
  trackingUrl,
}: {
  orderId: string;
  method: FulfilmentMethod | null | undefined;
  current: FulfilmentStatus;
  trackingNumber: string | null;
  trackingUrl: string | null;
}) {
  const store = useStore();
  const [state, formAction, pending] = useActionState<FulfilmentStatusFormState, FormData>(
    updateFulfilmentStatusAction.bind(null, store, orderId),
    {},
  );
  const values = state.values ?? { status: current, trackingNumber, trackingUrl };

  return (
    <form key={state.attempt ?? 0} action={formAction} className="flex flex-col gap-3 max-w-lg">
      <Fields method={method} values={values} pending={pending} />
      {state.error && (
        <p role="alert" className="text-sm text-red-600">
          {state.error}
        </p>
      )}
    </form>
  );
}

function Fields({
  method,
  values,
  pending,
}: {
  method: FulfilmentMethod | null | undefined;
  values: { status: string; trackingNumber: string | null; trackingUrl: string | null };
  pending: boolean;
}) {
  const [status, setStatus] = useState(values.status);
  const steps = stepsFor(method);

  return (
    <>
      <label className="flex flex-col gap-1 text-sm">
        Fulfilment
        <select name="status" value={status} onChange={(e) => setStatus(e.target.value)} className={input}>
          {steps.map((step) => (
            <option key={step.value} value={step.value}>
              {step.label}
            </option>
          ))}
        </select>
        {(status === "ReadyForCollection" || status === "Shipped") && (
          <span className="text-xs text-ink-muted">The shopper gets an email when you save this step.</span>
        )}
      </label>
      {status === "Shipped" && (
        <>
          <label className="flex flex-col gap-1 text-sm">
            Tracking number <span className="text-xs text-ink-muted">(optional)</span>
            <input name="trackingNumber" maxLength={100} defaultValue={values.trackingNumber ?? ""} className={input} />
          </label>
          <label className="flex flex-col gap-1 text-sm">
            Tracking link <span className="text-xs text-ink-muted">(optional, starts with https://)</span>
            <input name="trackingUrl" type="url" maxLength={500} defaultValue={values.trackingUrl ?? ""} className={input} />
          </label>
        </>
      )}
      <button
        type="submit"
        disabled={pending}
        className="bg-ink text-white rounded-lg px-4 py-2 text-sm font-semibold disabled:opacity-50 w-fit"
      >
        {pending ? "Saving…" : "Save fulfilment"}
      </button>
    </>
  );
}
