"use client";

import { useActionState, useState } from "react";
import { useStore } from "@/lib/use-store";
import { homepagePresets, homepageSectionInfo, isHomepageSection } from "@/features/storefront/section-info";
import { HomepageSection } from "@/types/store-settings";
import { HomepageFormState, updateHomepageAction } from "./homepage-actions";

interface ProductOption {
  id: string;
  name: string;
  isActive: boolean;
  hasImage: boolean;
}

/**
 * Chooses which homepage sections show, and in what order. Shown sections are listed first, in their order;
 * the rest follow, unticked. Presets fill the list in one click, and the owner can adjust from there.
 */
export function HomepageLayoutForm({
  initialSections,
  initialSpotlightProductId,
  initialHeroProductId,
  initialDropsLabel,
  products,
}: {
  initialSections: string[];
  initialSpotlightProductId: string | null;
  initialHeroProductId: string | null;
  initialDropsLabel: string;
  products: ProductOption[];
}) {
  const store = useStore();
  const [state, formAction, pending] = useActionState<HomepageFormState, FormData>(updateHomepageAction.bind(null, store), {});
  const [shown, setShown] = useState<HomepageSection[]>(initialSections.filter(isHomepageSection));
  // Controlled, so a refused save (React resets the form after an action) keeps what the owner typed.
  const [dropsLabel, setDropsLabel] = useState(initialDropsLabel);

  const hidden = homepageSectionInfo.map((s) => s.key).filter((key) => !shown.includes(key));
  const info = (key: HomepageSection) => homepageSectionInfo.find((s) => s.key === key)!;

  const move = (index: number, step: -1 | 1) =>
    setShown((current) => {
      const next = [...current];
      [next[index], next[index + step]] = [next[index + step], next[index]];
      return next;
    });

  return (
    <form action={formAction} className="flex flex-col gap-5 max-w-lg">
      <input type="hidden" name="sections" value={JSON.stringify(shown)} />

      <div className="flex flex-wrap items-center gap-2 text-sm">
        <span className="text-ink-muted">Start from:</span>
        {homepagePresets.map((preset) => (
          <button
            key={preset.name}
            type="button"
            onClick={() => setShown(preset.sections)}
            className="border border-border rounded-lg px-3 py-1.5 hover:border-ink"
          >
            {preset.name}
          </button>
        ))}
      </div>

      <ul className="divide-y divide-border border border-border rounded-lg" aria-label="Homepage sections">
        {shown.map((key, index) => (
          <li key={key} className="flex items-center gap-3 p-3">
            <input
              type="checkbox"
              checked
              onChange={() => setShown((current) => current.filter((k) => k !== key))}
              aria-label={`Show ${info(key).label}`}
            />
            <div className="flex-1">
              <p className="text-sm font-medium">
                {index + 1}. {info(key).label}
              </p>
              <p className="text-xs text-ink-muted">{info(key).description}</p>
            </div>
            <button type="button" onClick={() => move(index, -1)} disabled={index === 0} aria-label={`Move ${info(key).label} up`} className="px-1 disabled:opacity-30">
              ↑
            </button>
            <button
              type="button"
              onClick={() => move(index, 1)}
              disabled={index === shown.length - 1}
              aria-label={`Move ${info(key).label} down`}
              className="px-1 disabled:opacity-30"
            >
              ↓
            </button>
          </li>
        ))}
        {hidden.map((key) => (
          <li key={key} className="flex items-center gap-3 p-3 text-ink-muted">
            <input
              type="checkbox"
              checked={false}
              onChange={() => setShown((current) => [...current, key])}
              aria-label={`Show ${info(key).label}`}
            />
            <div className="flex-1">
              <p className="text-sm">{info(key).label}</p>
              <p className="text-xs">{info(key).description}</p>
            </div>
          </li>
        ))}
      </ul>

      <label className="flex flex-col gap-1 text-sm">
        Spotlight product
        <select
          name="spotlightProductId"
          defaultValue={initialSpotlightProductId ?? ""}
          className="border border-border rounded-lg px-3 py-2 bg-surface"
        >
          <option value="">None</option>
          {products.map((product) => (
            <option key={product.id} value={product.id}>
              {product.name}
              {product.isActive ? "" : " (inactive)"}
            </option>
          ))}
        </select>
        <span className="text-xs text-ink-muted">
          Shown by the Spotlight section. If the product or its category is inactive, the section hides itself.
        </span>
      </label>

      <label className="flex flex-col gap-1 text-sm">
        Hero image
        <select
          name="heroProductId"
          defaultValue={initialHeroProductId ?? ""}
          className="border border-border rounded-lg px-3 py-2 bg-surface"
        >
          <option value="">Choose automatically</option>
          {products
            .filter((product) => product.hasImage)
            .map((product) => (
              <option key={product.id} value={product.id}>
                {product.name}
                {product.isActive ? "" : " (inactive)"}
              </option>
            ))}
        </select>
        <span className="text-xs text-ink-muted">
          The product photo shown in the hero. Only products with a photo are listed. If the product is hidden or
          its photo is removed, the hero picks another photo itself.
        </span>
      </label>

      <label className="flex flex-col gap-1 text-sm">
        Name for drops
        <input
          name="dropsLabel"
          value={dropsLabel}
          onChange={(event) => setDropsLabel(event.target.value)}
          maxLength={40}
          placeholder="Drops"
          className="border border-border rounded-lg px-3 py-2 bg-surface"
        />
        <span className="text-xs text-ink-muted">
          What shoppers see your drops called, for example Events or Collections: the menu link, the page and the
          homepage section. Leave blank for &quot;Drops&quot;.
        </span>
      </label>

      {state.error && (
        <p role="alert" className="text-sm text-red-600">
          {state.error}
        </p>
      )}
      <button
        type="submit"
        disabled={pending || shown.length === 0}
        className="self-start px-5 py-2.5 rounded-lg bg-ink text-white text-sm font-semibold disabled:opacity-50"
      >
        {pending ? "Saving…" : "Save homepage layout"}
      </button>
    </form>
  );
}
