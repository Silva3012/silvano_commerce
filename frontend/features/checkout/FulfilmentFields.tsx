"use client";

import { DeliveryAddress, FulfilmentMethod, PROVINCES } from "@/types/order";
import { StoreFulfilment } from "@/types/store-settings";

export interface FulfilmentChoice {
  method: FulfilmentMethod;
  address: DeliveryAddress;
  note: string;
}

export const EMPTY_ADDRESS: DeliveryAddress = { line1: "", line2: null, suburb: "", city: "", province: "", postalCode: "" };

/** The first way the store offers: what checkout starts on. */
export function defaultMethod(offers: StoreFulfilment): FulfilmentMethod {
  return offers.offersCollection ? "Collection" : "Delivery";
}

const input = "w-full border border-border rounded-lg px-3 py-2.5 text-base bg-white sm:py-2 sm:text-sm";

/**
 * "How would you like to get your order?": collect or deliver (only the ways the store offers; one way is shown as
 * text, not a choice), a South African address for delivery, and an optional note. The store arranges both itself.
 */
export function FulfilmentFields({
  offers,
  storeAddress,
  value,
  onChange,
}: {
  offers: StoreFulfilment;
  /** The address from the store's contact details, shown for collection when the owner wrote no details. */
  storeAddress: string | null;
  value: FulfilmentChoice;
  onChange: (next: FulfilmentChoice) => void;
}) {
  const both = offers.offersCollection && offers.offersDelivery;
  const setAddress = (field: keyof DeliveryAddress, text: string) =>
    onChange({ ...value, address: { ...value.address, [field]: text } });
  // The owner's own words as written; otherwise the store's address from its contact details.
  const collectionInfo =
    offers.collectionDetails ??
    (storeAddress ? `Collect from: ${storeAddress}` : "The store will let you know where and when to collect.");

  return (
    <fieldset className="space-y-3">
      <legend className="font-medium mb-2">How would you like to get your order?</legend>
      {both ? (
        <div className="flex flex-wrap gap-2" role="radiogroup">
          {(["Collection", "Delivery"] as const).map((method) => (
            <label
              key={method}
              className={`flex min-h-11 items-center gap-2 border rounded-lg px-3 py-2 text-sm cursor-pointer ${
                value.method === method ? "border-ink" : "border-border"
              }`}
            >
              <input
                type="radio"
                name="fulfilmentMethod"
                value={method}
                checked={value.method === method}
                onChange={() => onChange({ ...value, method })}
              />
              {method === "Collection" ? "Collect" : "Deliver to me"}
            </label>
          ))}
        </div>
      ) : (
        <p className="text-sm">{offers.offersCollection ? "This store offers collection only." : "This store delivers your order."}</p>
      )}

      {value.method === "Collection" ? (
        <p className="text-sm text-ink-muted whitespace-pre-line">
          {collectionInfo}
        </p>
      ) : (
        <div className="space-y-3">
          <p className="text-sm text-ink-muted whitespace-pre-line">
            {offers.deliveryDetails
              ? offers.deliveryDetails
              : "The store arranges delivery and will be in touch about when it arrives."}{" "}
            No delivery fee is added to your order.
          </p>
          <div>
            <label htmlFor="addressLine1" className="block text-sm text-ink-muted mb-1">
              Street address
            </label>
            <input
              id="addressLine1"
              required
              maxLength={200}
              autoComplete="address-line1"
              value={value.address.line1}
              onChange={(e) => setAddress("line1", e.target.value)}
              className={input}
            />
          </div>
          <div>
            <label htmlFor="addressLine2" className="block text-sm text-ink-muted mb-1">
              Complex, building or unit <span className="text-ink-muted">(optional)</span>
            </label>
            <input
              id="addressLine2"
              maxLength={200}
              autoComplete="address-line2"
              value={value.address.line2 ?? ""}
              onChange={(e) => setAddress("line2", e.target.value)}
              className={input}
            />
          </div>
          <div className="grid gap-3 sm:grid-cols-2">
            <div>
              <label htmlFor="addressSuburb" className="block text-sm text-ink-muted mb-1">
                Suburb
              </label>
              <input
                id="addressSuburb"
                required
                maxLength={100}
                value={value.address.suburb}
                onChange={(e) => setAddress("suburb", e.target.value)}
                className={input}
              />
            </div>
            <div>
              <label htmlFor="addressCity" className="block text-sm text-ink-muted mb-1">
                City or town
              </label>
              <input
                id="addressCity"
                required
                maxLength={100}
                autoComplete="address-level2"
                value={value.address.city}
                onChange={(e) => setAddress("city", e.target.value)}
                className={input}
              />
            </div>
            <div>
              <label htmlFor="addressProvince" className="block text-sm text-ink-muted mb-1">
                Province
              </label>
              <select
                id="addressProvince"
                required
                value={value.address.province}
                onChange={(e) => setAddress("province", e.target.value)}
                className={input}
              >
                <option value="">Choose…</option>
                {PROVINCES.map((province) => (
                  <option key={province} value={province}>
                    {province}
                  </option>
                ))}
              </select>
            </div>
            <div>
              <label htmlFor="addressPostalCode" className="block text-sm text-ink-muted mb-1">
                Postal code
              </label>
              <input
                id="addressPostalCode"
                required
                inputMode="numeric"
                pattern="[0-9]{4}"
                maxLength={4}
                autoComplete="postal-code"
                title="4 digits"
                value={value.address.postalCode}
                onChange={(e) => setAddress("postalCode", e.target.value)}
                className={input}
              />
            </div>
          </div>
        </div>
      )}

      <div>
        <label htmlFor="fulfilmentNote" className="block text-sm text-ink-muted mb-1">
          Note for the store <span className="text-ink-muted">(optional)</span>
        </label>
        <textarea
          id="fulfilmentNote"
          rows={2}
          maxLength={500}
          value={value.note}
          onChange={(e) => onChange({ ...value, note: e.target.value })}
          placeholder={value.method === "Delivery" ? "e.g. a Pudo locker you'd like, or a gate code" : "e.g. when you plan to collect"}
          className={input}
        />
      </div>
    </fieldset>
  );
}

/** One line for the confirmation: how this order arrives. */
export function describeFulfilment(method: FulfilmentMethod, address: DeliveryAddress | null): string {
  if (method === "Collection" || !address) return "You'll collect this order. The store will confirm where and when.";
  const parts = [address.line1, address.line2, address.suburb, address.city, `${address.province} ${address.postalCode}`];
  return `Delivery to ${parts.filter(Boolean).join(", ")}. The store will be in touch about when it arrives.`;
}
