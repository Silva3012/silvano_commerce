"use client";

import { useActionState } from "react";
import { useStore } from "@/lib/use-store";
import { StoreFulfilment } from "@/types/store-settings";
import { FulfilmentFormState, updateStoreFulfilmentAction } from "./fulfilment-actions";

const MAX_DETAILS = 300;

/**
 * Collection and delivery: which ways the store offers (at least one; the API refuses none) and what checkout tells
 * shoppers about each. Remounted with the submitted values after a refused save, like the contact form.
 */
export function StoreFulfilmentForm({ initial }: { initial: StoreFulfilment }) {
  const store = useStore();
  const [state, formAction, pending] = useActionState<FulfilmentFormState, FormData>(
    updateStoreFulfilmentAction.bind(null, store),
    {},
  );
  const values = state.values ?? initial;

  return (
    <form key={state.attempt ?? 0} action={formAction} className="flex flex-col gap-5 max-w-lg">
      <fieldset className="flex flex-col gap-2">
        <label className="flex items-start gap-2.5 text-sm">
          <input type="checkbox" name="offersCollection" defaultChecked={values.offersCollection} className="mt-0.5" />
          <span>
            Shoppers can collect
            <span className="block text-ink-muted">They collect from you; you tell them where and when.</span>
          </span>
        </label>
        <label className="flex flex-col gap-1 text-sm pl-6">
          Collection details
          <textarea
            name="collectionDetails"
            maxLength={MAX_DETAILS}
            rows={2}
            defaultValue={values.collectionDetails ?? ""}
            placeholder="Collect from our Melville studio, weekdays 9 to 5."
            className="border border-border rounded-lg px-3 py-2"
          />
          <span className="text-xs text-ink-muted">
            Shown at checkout and in the order email. Left empty, shoppers see your address from the contact details.
          </span>
        </label>
      </fieldset>

      <fieldset className="flex flex-col gap-2">
        <label className="flex items-start gap-2.5 text-sm">
          <input type="checkbox" name="offersDelivery" defaultChecked={values.offersDelivery} className="mt-0.5" />
          <span>
            Shoppers can ask for delivery
            <span className="block text-ink-muted">
              They give an address; you arrange and pay for delivery. Nothing is added to their total.
            </span>
          </span>
        </label>
        <label className="flex flex-col gap-1 text-sm pl-6">
          Delivery details
          <textarea
            name="deliveryDetails"
            maxLength={MAX_DETAILS}
            rows={2}
            defaultValue={values.deliveryDetails ?? ""}
            placeholder="We deliver in Gauteng within 3 working days and will WhatsApp you."
            className="border border-border rounded-lg px-3 py-2"
          />
          <span className="text-xs text-ink-muted">Shown at checkout when a shopper chooses delivery.</span>
        </label>
      </fieldset>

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
        {pending ? "Saving…" : "Save collection and delivery"}
      </button>
    </form>
  );
}
