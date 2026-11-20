/** The longest side a photo is shrunk to before it's sent anywhere: enough for the AI and for the storefront. */
export const MAX_IMAGE_SIDE = 1000;

/**
 * Shrinks a photo in the browser so its longest side is at most 1000 px, as a JPEG (WebP and PNG photos too, so
 * transparency becomes white). Small photos are re-encoded at their own size. This keeps uploads well under the
 * API's 2 MB limit without a server-side image library.
 */
export async function resizeImage(file: File, maxSide = MAX_IMAGE_SIDE): Promise<File> {
  const bitmap = await createImageBitmap(file);
  try {
    const scale = Math.min(1, maxSide / Math.max(bitmap.width, bitmap.height));
    const width = Math.max(1, Math.round(bitmap.width * scale));
    const height = Math.max(1, Math.round(bitmap.height * scale));
    const canvas = document.createElement("canvas");
    canvas.width = width;
    canvas.height = height;
    const context = canvas.getContext("2d");
    if (!context) throw new Error("This browser can't resize photos.");
    context.fillStyle = "#ffffff";
    context.fillRect(0, 0, width, height);
    context.drawImage(bitmap, 0, 0, width, height);
    const blob = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, "image/jpeg", 0.85));
    if (!blob) throw new Error("The photo couldn't be prepared. Try another one.");
    const name = file.name.replace(/\.[^.]+$/, "") || "photo";
    return new File([blob], `${name}.jpg`, { type: "image/jpeg" });
  } finally {
    bitmap.close();
  }
}
