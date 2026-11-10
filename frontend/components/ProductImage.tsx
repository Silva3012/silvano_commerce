import Image from "next/image";

/**
 * A product photo filling its box (give the box its size and shape via `className`, e.g. an aspect ratio).
 * Goes through Next.js's image optimizer: the browser downloads a WebP sized for how wide the photo is shown
 * (`sizes`), not the full upload, and the result is cached. See `images` in next.config.ts.
 */
export function ProductImage({
  src,
  alt,
  sizes,
  className = "",
  imageClassName = "",
  priority = false,
}: {
  src: string;
  alt: string;
  /** How wide the photo is displayed, as a CSS sizes value, e.g. "(max-width: 640px) 100vw, 300px". */
  sizes: string;
  className?: string;
  imageClassName?: string;
  /** For the first thing on screen (hero, product photo): load it straight away rather than lazily. */
  priority?: boolean;
}) {
  return (
    <div className={`relative overflow-hidden ${className}`}>
      <Image src={src} alt={alt} fill sizes={sizes} priority={priority} className={`object-cover ${imageClassName}`} />
    </div>
  );
}
