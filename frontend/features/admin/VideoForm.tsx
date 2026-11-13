"use client";

import { useActionState } from "react";
import { useStore } from "@/lib/use-store";
import { StoreVideo } from "@/types/video";
import { VideoFormState, createVideoAction, updateVideoAction } from "./videos-actions";

/** Adds a video, or edits one when `video` is given. The API checks the link; its message is shown here. */
export function VideoForm({ video }: { video?: StoreVideo }) {
  const store = useStore();
  const action = video ? updateVideoAction.bind(null, store, video.id) : createVideoAction.bind(null, store);
  const [state, formAction, pending] = useActionState<VideoFormState, FormData>(action, {});

  return (
    <form action={formAction} className="flex flex-wrap items-end gap-3">
      <label className="flex flex-col gap-1 text-xs">
        Title
        <input
          name="title"
          type="text"
          required
          maxLength={200}
          defaultValue={video?.title}
          className="border border-border rounded px-2 py-1 text-sm w-56"
        />
      </label>
      <label className="flex flex-col gap-1 text-xs">
        YouTube link
        <input
          name="url"
          type="text"
          inputMode="url"
          required
          maxLength={2048}
          defaultValue={video?.url}
          placeholder="https://www.youtube.com/watch?v=…"
          className="border border-border rounded px-2 py-1 text-sm w-80"
        />
      </label>
      <button
        type="submit"
        disabled={pending}
        className="border border-border rounded px-3 py-1.5 text-sm disabled:opacity-50 hover:border-ink"
      >
        {pending ? "Saving…" : video ? "Save" : "Add video"}
      </button>
      {state.error && (
        <p role="alert" className="text-sm text-red-600 w-full">
          {state.error}
        </p>
      )}
    </form>
  );
}
