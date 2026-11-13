"use client";

import { useState } from "react";
import { ProductImage } from "@/components/ProductImage";
import { isYouTubeVideoId, youTubeEmbedUrl, youTubeThumbnailUrl } from "./youtube";

/**
 * A click-to-play YouTube video. Until the visitor presses play, the page shows only the video's thumbnail, so
 * YouTube's player (and its cookies) never load for visitors who don't watch. Pressing play swaps in the
 * privacy-enhanced youtube-nocookie.com player.
 */
export function YouTubeEmbed({ videoId, title, sizes }: { videoId: string; title: string; sizes: string }) {
  const [playing, setPlaying] = useState(false);

  if (!isYouTubeVideoId(videoId)) return null;

  return (
    <div className="relative w-full aspect-video rounded-2xl overflow-hidden border border-border bg-ink">
      {playing ? (
        <iframe
          src={youTubeEmbedUrl(videoId)}
          title={title}
          className="absolute inset-0 w-full h-full"
          allow="accelerometer; autoplay; clipboard-write; encrypted-media; gyroscope; picture-in-picture"
          referrerPolicy="strict-origin-when-cross-origin"
          allowFullScreen
        />
      ) : (
        <button
          type="button"
          onClick={() => setPlaying(true)}
          aria-label={`Play video: ${title}`}
          className="group absolute inset-0 w-full h-full"
        >
          <ProductImage src={youTubeThumbnailUrl(videoId)} alt="" sizes={sizes} className="h-full w-full" />
          <span className="absolute inset-0 bg-black/20 group-hover:bg-black/30 transition-colors" aria-hidden="true" />
          <span
            className="absolute left-1/2 top-1/2 -translate-x-1/2 -translate-y-1/2 flex items-center justify-center w-16 h-16 rounded-full bg-white/90 group-hover:bg-white shadow"
            aria-hidden="true"
          >
            <svg width="26" height="26" viewBox="0 0 24 24" className="ml-1 text-ink">
              <path d="M8 5v14l11-7z" fill="currentColor" />
            </svg>
          </span>
        </button>
      )}
    </div>
  );
}
