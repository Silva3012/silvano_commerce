import { YouTubeEmbed } from "@/features/videos/YouTubeEmbed";
import { HomepageData } from "./types";

/** The store's videos: the first one large, the rest in a grid below it. */
export function VideosSection({ videos }: HomepageData) {
  if (videos.length === 0) return null;
  const [lead, ...rest] = videos;

  return (
    <section className="pb-16 md:pb-20 flex flex-col gap-7" aria-labelledby="videos-heading">
      <h2 id="videos-heading" className="font-display text-2xl font-medium">Watch</h2>
      <figure className="flex flex-col gap-3">
        <YouTubeEmbed videoId={lead.videoId} title={lead.title} sizes="(max-width: 1152px) 100vw, 1056px" />
        <figcaption className="font-display text-lg font-medium">{lead.title}</figcaption>
      </figure>
      {rest.length > 0 && (
        <div className="grid gap-7" style={{ gridTemplateColumns: "repeat(auto-fill, minmax(260px, 1fr))" }}>
          {rest.map((video) => (
            <figure key={video.id} className="flex flex-col gap-2.5">
              <YouTubeEmbed videoId={video.videoId} title={video.title} sizes="(max-width: 600px) 100vw, 360px" />
              <figcaption className="text-[15px] font-semibold">{video.title}</figcaption>
            </figure>
          ))}
        </div>
      )}
    </section>
  );
}
