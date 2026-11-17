"use client";

import { useActionState, useState, useSyncExternalStore, useTransition } from "react";
import { useStore } from "@/lib/use-store";
import { StorePolicyKind } from "@/types/store-policy";
import { PolicyFormState, policyTemplateAction, savePolicyAction } from "./policy-actions";

/**
 * Edits one policy. The text is held in state (a controlled textarea), so a refused save keeps what the owner wrote,
 * and "Start from template" can fill it in without publishing anything.
 */
const subscribeToNothing = () => () => {};

export function PolicyEditor({ kind, title, initialBody }: { kind: StorePolicyKind; title: string; initialBody: string }) {
  const store = useStore();
  const [body, setBody] = useState(initialBody);
  const [templateError, setTemplateError] = useState<string | null>(null);
  const [loadingTemplate, startLoadingTemplate] = useTransition();
  const [state, formAction, pending] = useActionState<PolicyFormState, FormData>(savePolicyAction.bind(null, store, kind), {});
  // False in the server-rendered HTML, true once React runs: the template button only works then, so it stays
  // disabled until it can actually respond rather than swallowing an early click.
  const interactive = useSyncExternalStore(subscribeToNothing, () => true, () => false);

  const applyTemplate = () => {
    if (body.trim() && !window.confirm(`Replace what's in the ${title.toLowerCase()} box with the template?`)) return;
    startLoadingTemplate(async () => {
      const result = await policyTemplateAction(store, kind);
      if (result.body) {
        setBody(result.body);
        setTemplateError(null);
      } else {
        setTemplateError(result.error ?? "Couldn't load the template.");
      }
    });
  };

  return (
    <form action={formAction} className="flex flex-col gap-3">
      <div className="flex flex-wrap items-center gap-3">
        <button
          type="button"
          onClick={applyTemplate}
          disabled={!interactive || loadingTemplate}
          className="border border-border rounded-lg px-3 py-1.5 text-sm hover:border-ink disabled:opacity-50"
        >
          {loadingTemplate ? "Loading…" : "Start from template"}
        </button>
        <span className="text-xs text-ink-muted">Fill in or delete everything in [square brackets] before publishing.</span>
      </div>
      <label className="sr-only" htmlFor={`policy-${kind}`}>
        {title}
      </label>
      <textarea
        id={`policy-${kind}`}
        name="body"
        value={body}
        onChange={(e) => setBody(e.target.value)}
        rows={14}
        maxLength={20000}
        className="border border-border rounded-lg px-3 py-2 text-sm font-mono leading-relaxed"
      />
      <p className="text-xs text-ink-muted">
        Start a line with &quot;## &quot; for a heading and &quot;- &quot; for a bullet; leave a blank line between paragraphs.
      </p>
      {(state.error || templateError) && (
        <p role="alert" className="text-sm text-red-600">
          {state.error ?? templateError}
        </p>
      )}
      <button
        type="submit"
        disabled={pending || !body.trim()}
        className="self-start bg-ink text-white rounded-lg px-4 py-2 text-sm font-semibold disabled:opacity-50"
      >
        {pending ? "Publishing…" : initialBody ? "Save changes" : "Publish"}
      </button>
    </form>
  );
}
