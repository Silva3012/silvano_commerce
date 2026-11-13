import { BackLink } from "@/components/layout/BackLink";
import { ProductImage } from "@/components/ProductImage";
import { ConfirmButton } from "@/features/admin/ConfirmButton";
import { requireAdminToken } from "@/features/admin/require-token";
import { VideoForm } from "@/features/admin/VideoForm";
import { getAdminVideos } from "@/features/admin/videos-api";
import { deleteVideoAction, moveVideoAction, setVideoActiveAction } from "@/features/admin/videos-actions";
import { youTubeThumbnailUrl } from "@/features/videos/youtube";
import { storePath } from "@/lib/store-path";

export default async function AdminVideosPage({ params }: PageProps<"/s/[store]/admin/videos">) {
  const { store } = await params;
  const session = await requireAdminToken(store);
  const videos = await getAdminVideos(session);

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href={storePath(store, "/admin")} label="Admin" />
      <h1 className="font-display text-2xl font-medium mb-2">Videos</h1>
      <p className="text-sm text-ink-muted mb-6 max-w-xl">
        YouTube videos shown on your storefront, in this order. Paste a YouTube link; the video stays on YouTube.
        To show them on your homepage, add the Videos section under Store settings → Homepage layout.
      </p>

      {videos.length === 0 ? (
        <p className="text-sm text-ink-muted mb-6">No videos yet.</p>
      ) : (
        <ol className="divide-y divide-border border border-border rounded-lg mb-8">
          {videos.map((video, index) => (
            <li key={video.id} className="p-4 flex flex-wrap items-center gap-4" data-testid="admin-video">
              <ProductImage
                src={youTubeThumbnailUrl(video.videoId)}
                alt=""
                sizes="128px"
                className="w-32 aspect-video rounded border border-border shrink-0"
              />
              <div className="flex-1 min-w-[200px]">
                <p className="font-medium">
                  {video.title}
                  {!video.isActive && (
                    <span className="ml-2 text-xs text-ink-muted border border-border rounded px-1.5 py-0.5">Hidden</span>
                  )}
                </p>
                <a href={video.url} target="_blank" rel="noopener noreferrer" className="text-xs text-ink-muted hover:text-accent break-all">
                  {video.url}
                </a>
              </div>

              <div className="flex items-center gap-3 text-sm">
                <form action={moveVideoAction.bind(null, store)}>
                  <input type="hidden" name="id" value={video.id} />
                  <input type="hidden" name="direction" value="up" />
                  <button type="submit" disabled={index === 0} aria-label={`Move ${video.title} up`} className="px-1 disabled:opacity-30">
                    ↑
                  </button>
                </form>
                <form action={moveVideoAction.bind(null, store)}>
                  <input type="hidden" name="id" value={video.id} />
                  <input type="hidden" name="direction" value="down" />
                  <button
                    type="submit"
                    disabled={index === videos.length - 1}
                    aria-label={`Move ${video.title} down`}
                    className="px-1 disabled:opacity-30"
                  >
                    ↓
                  </button>
                </form>
                <form action={setVideoActiveAction.bind(null, store)}>
                  <input type="hidden" name="id" value={video.id} />
                  <input type="hidden" name="active" value={String(!video.isActive)} />
                  <button type="submit" className="text-ink-muted hover:text-ink">
                    {video.isActive ? "Hide" : "Show"}
                  </button>
                </form>
                <form action={deleteVideoAction.bind(null, store)}>
                  <input type="hidden" name="id" value={video.id} />
                  <ConfirmButton message={`Delete "${video.title}"? This can't be undone.`} className="text-ink-muted hover:text-red-600">
                    Delete
                  </ConfirmButton>
                </form>
              </div>

              <details className="w-full">
                <summary className="text-sm text-ink-muted cursor-pointer w-fit">Edit</summary>
                <div className="pt-3">
                  <VideoForm video={video} />
                </div>
              </details>
            </li>
          ))}
        </ol>
      )}

      <h2 className="font-medium mb-2">Add video</h2>
      <VideoForm />
    </main>
  );
}
