"use client";

import { useActionState, useEffect, useState } from "react";
import { ResendVerificationForm } from "./ResendVerificationForm";
import { SignupState, SlugAvailability, checkSlugAction, signupAction } from "./actions";

/** "Crumb & Co." → "crumb-and-co" */
function suggestSlug(name: string): string {
  return name
    .toLowerCase()
    .replace(/&/g, " and ")
    .replace(/[^a-z0-9]+/g, "-")
    .replace(/^-+|-+$/g, "")
    .slice(0, 63)
    .replace(/-+$/g, "");
}

export function SignupForm() {
  const [state, formAction, pending] = useActionState<SignupState, FormData>(signupAction, {});
  const [storeName, setStoreName] = useState("");
  const [slug, setSlug] = useState("");
  const [slugEdited, setSlugEdited] = useState(false);
  const [availability, setAvailability] = useState<{ slug: string; result: SlugAvailability } | null>(null);

  const effectiveSlug = slugEdited ? slug : suggestSlug(storeName);

  // Check the address shortly after typing stops, so it's not a request per keystroke.
  useEffect(() => {
    if (effectiveSlug.length < 3) return;
    let cancelled = false;
    const timer = setTimeout(async () => {
      const result = await checkSlugAction(effectiveSlug);
      if (!cancelled) setAvailability({ slug: effectiveSlug, result });
    }, 350);
    return () => {
      cancelled = true;
      clearTimeout(timer);
    };
  }, [effectiveSlug]);

  if (state.sentTo) {
    return (
      <div role="status" className="max-w-md flex flex-col gap-3">
        <h2 className="font-display text-xl font-medium">Check your email</h2>
        <p className="text-sm text-ink-muted">
          We sent a link to <strong className="text-ink">{state.sentTo}</strong>. Open it to confirm your address — your
          store opens and you&apos;re signed in. The link expires in 24 hours.
        </p>
        <p className="text-sm text-ink-muted">
          Not there after a few minutes? Check your spam folder, or send it again.
        </p>
        <ResendVerificationForm slug={state.slug} email={state.sentTo} />
      </div>
    );
  }

  const current = availability?.slug === effectiveSlug ? availability.result : null;

  return (
    <form action={formAction} className="flex flex-col gap-4 max-w-md">
      <label className="flex flex-col gap-1 text-sm">
        Store name
        <input
          name="storeName"
          required
          maxLength={100}
          value={storeName}
          onChange={(e) => setStoreName(e.target.value)}
          className="border border-border rounded-lg px-3 py-2"
        />
      </label>
      <label className="flex flex-col gap-1 text-sm">
        Store address
        <div className="flex items-center border border-border rounded-lg overflow-hidden bg-surface">
          <span className="pl-3 text-ink-muted text-sm select-none">/s/</span>
          <input
            name="slug"
            required
            maxLength={63}
            value={effectiveSlug}
            onChange={(e) => {
              setSlugEdited(true);
              setSlug(e.target.value.toLowerCase());
            }}
            className="flex-1 px-1 py-2 outline-none"
          />
        </div>
        <span aria-live="polite" className={`text-xs ${current && !current.available ? "text-red-600" : "text-ink-muted"}`}>
          {current
            ? current.available
              ? "That address is available."
              : current.reason
            : "Lowercase letters, numbers and hyphens."}
        </span>
      </label>
      <label className="flex flex-col gap-1 text-sm">
        Your email
        <input name="email" type="email" required autoComplete="email" className="border border-border rounded-lg px-3 py-2" />
      </label>
      <label className="flex flex-col gap-1 text-sm">
        Password
        <input
          name="password"
          type="password"
          required
          minLength={8}
          autoComplete="new-password"
          className="border border-border rounded-lg px-3 py-2"
        />
        <span className="text-xs text-ink-muted">At least 8 characters.</span>
      </label>
      {state.error && (
        <p role="alert" className="text-sm text-red-600">
          {state.error}
        </p>
      )}
      <button
        type="submit"
        disabled={pending || (current !== null && !current.available)}
        className="bg-ink text-white rounded-lg px-4 py-2.5 font-semibold disabled:opacity-50"
      >
        {pending ? "Creating your store…" : "Create store"}
      </button>
    </form>
  );
}
