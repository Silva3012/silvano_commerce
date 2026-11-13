// The API only ever stores a validated id; this check is a second line of defence before an address is built from it.
const VIDEO_ID = /^[A-Za-z0-9_-]{11}$/;

export function isYouTubeVideoId(id: string): boolean {
  return VIDEO_ID.test(id);
}

/** The privacy-enhanced embed address (no YouTube cookies until the visitor plays the video). */
export function youTubeEmbedUrl(id: string): string {
  return `https://www.youtube-nocookie.com/embed/${id}?autoplay=1&rel=0`;
}

export function youTubeThumbnailUrl(id: string): string {
  return `https://i.ytimg.com/vi/${id}/hqdefault.jpg`;
}
